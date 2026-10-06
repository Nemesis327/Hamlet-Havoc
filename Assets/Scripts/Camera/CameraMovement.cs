using UnityEngine;

public class CameraMovement : MonoBehaviour
{
    private Inputs inputs;
    [Header("Speed Values")]
    [SerializeField] private int camSpeed;
    [SerializeField] private int zoomSpeed;
    [Header("Min/Max Zoom")]
    [SerializeField] private int maxZoom;
    [SerializeField] private int minZoom;

    private void Start()
    {
        inputs = GameObject.FindGameObjectWithTag("InputManager")
            .GetComponent<Inputs>();
    }
    private void Update()
    {
        Move();
        Zoom();
    }

    private void Move()
    {
        transform.position += new Vector3(
            inputs.getCameraMovement().ReadValue<Vector2>().x,
            inputs.getCameraMovement().ReadValue<Vector2>().y,
            0
        ) * camSpeed * Time.deltaTime * Camera.main.orthographicSize / 5;
        //Time.deltaTime est là afin que le mouvement soit le même quelque
        //soit le FPS
    }

    private void Zoom()
    {
        float camZoom = GetComponent<Camera>().orthographicSize;

        // Zoom/Dezoom
        camZoom +=
            inputs.getCameraZoom().ReadValue<float>()
            * zoomSpeed * Time.deltaTime;
        // Min/Max
        camZoom = (camZoom < minZoom) ? minZoom
            : (camZoom > maxZoom) ? maxZoom : camZoom;

        GetComponent<Camera>().orthographicSize = camZoom;
    }
}
