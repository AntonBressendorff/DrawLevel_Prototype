using UnityEngine;

public class CoinPickup : MonoBehaviour
{
    public PhotoLevelController levelController;

    private bool collected = false;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collected || !collision.CompareTag("Player")) return;
        collected = true;

        if (levelController == null)
        {
            levelController = FindFirstObjectByType<PhotoLevelController>();
        }

        if (levelController != null)
        {
            levelController.CoinCollected();
        }
        else
        {
            Debug.LogError("CoinPickup: no PhotoLevelController found in scene");
        }

        Destroy(gameObject);
    }
}

