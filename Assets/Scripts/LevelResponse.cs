using System;

[Serializable]
public class ImagePoint
{
    public float x;
    public float y;
}

[Serializable]
public class ImageContour
{
    public ImagePoint[] points;
}

[Serializable]
public class LevelResponse
{
    public int width;
    public int height;

    public ImageContour[] contours;
}
