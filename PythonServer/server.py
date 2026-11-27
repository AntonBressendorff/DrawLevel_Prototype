
import cv2
import numpy as np
from fastapi import FastAPI, Request
from fastapi.responses import JSONResponse

app = FastAPI()

@app.post("/process")
async def process_image(request: Request):

    # Receive JPEG image from Unity
    image_bytes = await request.body()

    image_array = np.frombuffer(
        image_bytes,
        dtype=np.uint8
    )

    image = cv2.imdecode(
        image_array,
        cv2.IMREAD_COLOR
    )

    if image is None:
        return JSONResponse(
            {"error": "Could not read image"},
            status_code=400
        )

    height, width = image.shape[:2]

    # Convert to grayscale
    gray = cv2.cvtColor(
        image,
        cv2.COLOR_BGR2GRAY
    )

    # Reduce small image noise
    blurred = cv2.GaussianBlur(
        gray,
        (5, 5),
        0
    )

    # Convert black drawings to white pixels
    # White paper becomes black
    _, binary = cv2.threshold(
        blurred,
        140,
        255,
        cv2.THRESH_BINARY_INV
    )

    # Remove tiny noise
    kernel = np.ones((3, 3), np.uint8)

    binary = cv2.morphologyEx(
        binary,
        cv2.MORPH_OPEN,
        kernel
    )

    # Connect small gaps in drawn lines
    binary = cv2.morphologyEx(
        binary,
        cv2.MORPH_CLOSE,
        kernel
    )

    # Find contours of black drawings
    contours, hierarchy = cv2.findContours(
        binary,
        cv2.RETR_EXTERNAL,
        cv2.CHAIN_APPROX_SIMPLE
    )

    result_contours = []

    for contour in contours:

        # Ignore tiny noise
        if cv2.contourArea(contour) < 20:
            continue

        # Simplify contour
        epsilon = 1.5

        simplified = cv2.approxPolyDP(
            contour,
            epsilon,
            True
        )

        points = []

        for point in simplified:

            x, y = point[0]

            points.append({
                "x": float(x),
                "y": float(y)
            })

        if len(points) >= 3:

            result_contours.append({
                "points": points
            })

    # Return image dimensions and contour coordinates
    return {
        "width": width,
        "height": height,
        "contours": result_contours
    }


if __name__ == "__main__":

    import uvicorn

    uvicorn.run(
        app,
        host="127.0.0.1",
        port=8000
    )
