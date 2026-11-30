using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public class PhotoLevelController : MonoBehaviour
{
    [Header("Image Input")]
    public bool testImage = false;
    public Texture2D testImageTexture;

    [Header("References")]
    public Camera gameCamera;
    public Transform player;
    public GameObject coinPrefab;

    [Header("Python Server")]
    public string serverUrl = "http://127.0.0.1:8000/process";

    [Header("Level Settings")]
    public float pixelsPerUnit = 100f;
    public float wallThickness = 0.15f;

    private WebCamTexture webcam;
    private GameObject generatedRoot;
    private Texture2D currentTexture;
    private Sprite currentSprite;

    private float levelWidth;
    private float levelHeight;

    private bool hasCoinPosition = false;
    private Vector2 coinPosition;

    [Header("Coin Settings")]
    public float coinClearRadius = 0.3f;
    public float minCoinMoveDistance = 3f;

    private string status = "Starting camera...";

    private int score = 0;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (testImage)
        {
            status = "Test image mode. Press C to use the test image";
            return;
        }

        if (WebCamTexture.devices.Length == 0)
        {
            status = "No webcam detected.";
            return;
        }

        webcam = new WebCamTexture(
            WebCamTexture.devices[0].name,
            1280,
            720,
            30
        );

        webcam.Play();

        status = "Press C to take picture";
    }

    // Update is called once per frame
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.C))
        {
            Debug.Log("C pressed");
            CaptureImage();
        }
    }



    void CaptureImage()
    {
        Texture2D capture;

        if (testImage)
        {
            if (testImageTexture == null)
            {
                status = "No test image assigned.";
                return;
            }

            capture = CropTexture(testImageTexture);
        }
        else
        {
            if (webcam == null || !webcam.isPlaying)
            {
                status = "Camera is unavailable.";
                return;
            }

            // if (!webcam.didUpdateThisFrame)
            // {
            //     status = "Waiting for camera...";
            //     return;
            // }
            if (webcam.width < 100)
            {
                status = "Waiting for camera...";
                return;
            }

            capture = Crop(webcam);
        }

        status = "Sending image to Python...";

        StartCoroutine(ProcessImage(capture));
    }

    //for manually added images
    Texture2D CropTexture(Texture2D source)
    {
        int width = source.width;
        int height = source.height;

        float targetAspect = 16f / 9f;
        float sourceAspect = (float)width / height;

        int cropWidth = width;
        int cropHeight = height;

        if (sourceAspect > targetAspect)
            cropWidth = Mathf.RoundToInt(height * targetAspect);
        else
            cropHeight = Mathf.RoundToInt(width / targetAspect);

        int startX = (width - cropWidth) / 2;
        int startY = (height - cropHeight) / 2;

        // Copy into a readable RenderTexture first
        RenderTexture rt = RenderTexture.GetTemporary(width, height, 0);
        Graphics.Blit(source, rt);

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;

        Texture2D result = new Texture2D(
            cropWidth,
            cropHeight,
            TextureFormat.RGB24,
            false
        );

        result.ReadPixels(
            new Rect(startX, startY, cropWidth, cropHeight),
            0, 0
        );
        result.Apply();

        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        return result;
    }

    // for captured images
    Texture2D Crop(WebCamTexture source)
    {
        int width = source.width;
        int height = source.height;

        float targetAspect = 16f / 9f;
        float sourceAspect = (float)width / height;

        int cropWidth = width;
        int cropHeight = height;

        if (sourceAspect > targetAspect)
        {
            cropWidth = Mathf.RoundToInt(
                height * targetAspect
            );
        }
        else
        {
            cropHeight = Mathf.RoundToInt(
                width / targetAspect
            );
        }

        int startX = (width - cropWidth) / 2;
        int startY = (height - cropHeight) / 2;

        Color[] pixels = source.GetPixels(
            startX,
            startY,
            cropWidth,
            cropHeight
        );

        Texture2D result = new Texture2D(
            cropWidth,
            cropHeight,
            TextureFormat.RGB24,
            false
        );

        result.SetPixels(pixels);
        result.Apply();

        return result;
    }

    IEnumerator ProcessImage(Texture2D image)
    {
        byte[] imageData = image.EncodeToJPG(90);

        UnityWebRequest request = new UnityWebRequest(
            serverUrl,
            "POST"
        );

        request.uploadHandler =
            new UploadHandlerRaw(imageData);

        request.downloadHandler =
            new DownloadHandlerBuffer();

        request.SetRequestHeader(
            "Content-Type",
            "application/octet-stream"
        );

        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            status = "Python error: " + request.error;

            Debug.LogError(request.error);

            request.Dispose();
            Destroy(image);
            yield break;
        }

        string json = request.downloadHandler.text;

        LevelResponse response =
            JsonUtility.FromJson<LevelResponse>(json);

        if (response == null || response.contours == null)
        {
            status = "Invalid Python response.";

            request.Dispose();
            Destroy(image);
            yield break;
        }

        BuildLevel(image, response);

        status = "Level generated! Reach the coin.";

        request.Dispose();
    }

    void ClearPreviousLevel()
    {
        if (generatedRoot != null)
        {
            Destroy(generatedRoot);
            generatedRoot = null;
        }

        if (currentSprite != null)
        {
            Destroy(currentSprite);
            currentSprite = null;
        }

        if (currentTexture != null)
        {
            Destroy(currentTexture);
            currentTexture = null;
        }
    }

    void BuildLevel(Texture2D image, LevelResponse data)
    {
        ClearPreviousLevel();

        currentTexture = image;

        generatedRoot = new GameObject("GeneratedLevel");

        float worldWidth = data.width / pixelsPerUnit;
        float worldHeight = data.height / pixelsPerUnit;

        levelWidth = worldWidth;
        levelHeight = worldHeight;

        //create background from original capture
        GameObject background = new GameObject("Background");

        background.transform.SetParent(
            generatedRoot.transform
        );

        SpriteRenderer backgroundRenderer = 
            background.AddComponent<SpriteRenderer>();

        Sprite backgroundSprite = Sprite.Create(
            image,
            new Rect(0, 0, image.width, image.height),
            new Vector2(0.5f, 0.5f),
            pixelsPerUnit
        );

        currentSprite = backgroundSprite;

        backgroundRenderer.sprite = backgroundSprite;
        backgroundRenderer.sortingOrder = -10;

        //setup of camera
        gameCamera.transform.position =
            new Vector3(0, 0, -10);
        
        gameCamera.orthographic = true;
        gameCamera.orthographicSize = worldHeight / 2f;

        //generate platforms
        int platformLayer = LayerMask.NameToLayer("Platforms");

        foreach (ImageContour contour in data.contours)
        {
            if (contour.points == null ||
                contour.points.Length < 3)
            {
                continue;
            }

            GameObject platform = 
                new GameObject("DrawnPlatform");
            
            platform.transform.SetParent(
                generatedRoot.transform
            );

            platform.layer = platformLayer;

            PolygonCollider2D polygon =
                platform.AddComponent<PolygonCollider2D>();

            Vector2[] points =
                new Vector2[contour.points.Length];
            
            for (int i = 0; i < contour.points.Length; i++)
            {
                float x =
                    contour.points[i].x / pixelsPerUnit
                    - worldWidth / 2f;
                
                float y =
                    worldHeight / 2f
                    - contour.points[i].y / pixelsPerUnit;

                points[i] = new Vector2(x, y);
            }

            polygon.SetPath(0, points);
        }


        //generate outer bound based on image edges
        CreateBoundaries(worldWidth, worldHeight, generatedRoot.transform);
        
        // GameObject boundaries = 
        //     new GameObject("LevelBoundaries");

        // boundaries.transform.SetParent(
        //     generatedRoot.transform
        // );

        // EdgeCollider2D edge =
        //     boundaries.AddComponent<EdgeCollider2D>();

        // edge.edgeRadius = wallThickness / 2f;

        // edge.points = new Vector2[]
        // {
        //     new Vector2(-worldWidth / 2f, -worldHeight / 2f),
        //     new Vector2(-worldWidth / 2f, worldHeight / 2f),
        //     new Vector2(worldWidth / 2f, worldHeight / 2f),
        //     new Vector2(worldWidth / 2f, -worldHeight / 2f),
        //     new Vector2(-worldWidth / 2f, -worldHeight / 2f)
        // };

        // place the player near bottom of level
        player.position = new Vector3(
            0,
            -worldHeight / 2f + 0.8f,
            0
        );

        //ensure gen colliders are registered
        Physics2D.SyncTransforms();

        //spawn coin in upper half level
        // SpawnCoin(worldWidth, worldHeight);
        SpawnCoin();
    }

    private void CreateBoundaries(float width, float height, Transform parent)
    {
        float halfWidth = width / 2f;
        float halfHeight = height / 2f;

        // Side and top boundaries
        GameObject walls = new GameObject("Walls");
        walls.transform.SetParent(parent, false);

        EdgeCollider2D wallCollider =
            walls.AddComponent<EdgeCollider2D>();

        wallCollider.points = new Vector2[]
        {
            new Vector2(-halfWidth, -halfHeight),
            new Vector2(-halfWidth, halfHeight),
            new Vector2(halfWidth, halfHeight),
            new Vector2(halfWidth, -halfHeight)
        };

        // Bottom boundary - also acts as ground
        GameObject bottom = new GameObject("BottomBoundary");
        bottom.transform.SetParent(parent, false);
        bottom.layer = LayerMask.NameToLayer("Platforms");

        EdgeCollider2D bottomCollider =
            bottom.AddComponent<EdgeCollider2D>();

        bottomCollider.points = new Vector2[]
        {
            new Vector2(-halfWidth, -halfHeight),
            new Vector2(halfWidth, -halfHeight)
        };
    }

    // void SpawnCoin(float worldWidth, float worldHeight)
    // {
    //     Vector2 coinPosition = Vector2.zero;

    //     LayerMask platforms =
    //         LayerMask.GetMask("Platforms");
        
    //     bool foundPosition = false;

    //     for (int i = 0; i < 100; i++)
    //     {
    //         float x = Random.Range(
    //             -worldWidth / 2f + 0.5f,
    //             worldWidth / 2f - 0.5f
    //         );

    //         float y = Random.Range(
    //             0.2f,
    //             worldHeight / 2f - 0.5f
    //         );

    //         Vector2 candidate = new Vector2(x, y);

    //         if (!Physics2D.OverlapPoint(candidate, platforms))
    //         {
    //             coinPosition = candidate;
    //             foundPosition = true;
    //             break;
    //         }
    //     }

    //     if (!foundPosition)
    //     {
    //         coinPosition = new Vector2(
    //             0,
    //             worldHeight / 2f - 0.8f
    //         );
    //     }

    //     GameObject coin = Instantiate(
    //         coinPrefab,
    //         coinPosition,
    //         Quaternion.identity,
    //         generatedRoot.transform
    //     );

    //     CoinPickup pickup = coin.GetComponent<CoinPickup>();

    //     pickup.levelController = this;
    // }

    void SpawnCoin()
    {
        LayerMask platforms = LayerMask.GetMask("Platforms");

        bool inBounds = 
            Mathf.Abs(coinPosition.x) < levelWidth / 2f - 0.3f &&
            Mathf.Abs(coinPosition.y) < levelHeight / 2f - 0.3f; 
        
        if (!hasCoinPosition || !inBounds)
        {
            coinPosition = FindCoinPosition(null);
            hasCoinPosition = true;
        }

        GameObject coin = Instantiate(
            coinPrefab,
            coinPosition,
            Quaternion.identity,
            generatedRoot.transform
        );

        CoinPickup pickup = coin.GetComponent<CoinPickup>();

        pickup.levelController = this;
    }

    Vector2 FindCoinPosition(Vector2? avoid)
    {
        LayerMask platforms = LayerMask.GetMask("Platforms");

        for (int i = 0; i < 100; i++)
        {
            Vector2 candidate = new Vector2(
                Random.Range(-levelWidth / 2f + 0.5f, levelWidth / 2f - 0.5f),
                Random.Range(0.2f, levelHeight / 2f - 0.5f)
            );

            if (avoid.HasValue && Vector2.Distance(candidate, avoid.Value) < minCoinMoveDistance)
            {
                continue;
            }

            if (!Physics2D.OverlapCircle(candidate, coinClearRadius, platforms))
            {
                return candidate;
            }
        }

        //fallback
        return new Vector2(0, levelHeight / 2f - 0.8f);
    }

    public void CoinCollected()
    {
        score++;

        coinPosition = FindCoinPosition(coinPosition);
        hasCoinPosition = true;
        SpawnCoin();

        status = "Coin collected! Reach the new coin, or press C to edit level.";

        Debug.Log("Coins collected: " + score);
    }

    void OnGUI()
    {
        GUI.Label(
            new Rect(10, 10, 500, 30),
            "C = Take new picture | Space = Jump"
        );

        GUI.Label(
            new Rect(10, 70, 300, 30),
            "Coins: " + score
        );

        GUI.Label(
            new Rect(10, 40, 600, 30),
            status
        );

        if (webcam != null && webcam.isPlaying)
        {
            GUI.DrawTexture(
                new Rect(10, 110, 240, 135),
                webcam,
                ScaleMode.ScaleToFit
            );
        }
    }

    void OnDestroy()
    {
        if (webcam != null && webcam.isPlaying)
        {
            webcam.Stop();
        }

        ClearPreviousLevel();
    }

}

