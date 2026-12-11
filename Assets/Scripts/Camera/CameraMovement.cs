using UnityEngine;

/// <summary>
/// Déplacement et zoom de la caméra. Elle reste au-dessus de la carte et ne montre jamais
/// au-delà de la forêt qui l'entoure (<see cref="CameraBounds"/>), quel que soit le zoom.
/// </summary>
// Après les scripts qui placent la caméra (combat du menu, retour au village) : la limite s'applique en dernier.
[DefaultExecutionOrder(1000)]
public class CameraMovement : MonoBehaviour
{
    private Inputs inputs;
    private Camera view;
    [Header("Speed Values")]
    [SerializeField] private int camSpeed;
    [SerializeField] private int zoomSpeed;
    [Header("Min/Max Zoom")]
    [SerializeField] private int maxZoom;
    [SerializeField] private int minZoom;

    private void Awake()
    {
        view = GetComponent<Camera>();
    }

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

    private void LateUpdate()
    {
        KeepInsideForest();
    }

    private void Move()
    {
        transform.position += new Vector3(
            inputs.getCameraMovement().ReadValue<Vector2>().x,
            inputs.getCameraMovement().ReadValue<Vector2>().y,
            0
        ) * camSpeed * Time.deltaTime * view.orthographicSize / 5;
        //Time.deltaTime est là afin que le mouvement soit le même quelque
        //soit le FPS
    }

    private void Zoom()
    {
        view.orthographicSize +=
            inputs.getCameraZoom().ReadValue<float>()
            * zoomSpeed * Time.deltaTime;
    }

    /// <summary>Borne le zoom et la position : la vue reste dans la carte et sa forêt.</summary>
    private void KeepInsideForest()
    {
        if (view == null || !view.orthographic) return;

        Rect playable = CameraBounds.PlayableRect();
        Rect outer = CameraBounds.OuterRect(playable);
        view.orthographicSize = CameraBounds.ClampSize(view.orthographicSize, view.aspect, outer, minZoom, maxZoom);

        Vector3 position = transform.position;
        Vector2 center = CameraBounds.ClampCenter(position, view.orthographicSize, view.aspect, playable, outer);
        transform.position = new Vector3(center.x, center.y, position.z);
    }
}
