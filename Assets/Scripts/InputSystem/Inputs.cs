using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

public class Inputs : MonoBehaviour
{
    // Gestionnaire d'entrées, s'utilise avec les getters
    // s'utilise comme ceci :
    //
    // private void Start() {
    //      input.performed += Action;
    // }
    // private void Action(InputAction.CallbackContext) {
    //      logique de l'action
    // }


    private PlayerInputs actions;

    private InputAction cameraMovement;
    private InputAction cameraZoom;

    private Vector2 mousePos;
    private InputAction click;
    private InputAction rightClick;
    private InputAction testButton;


    // Getters
    public InputAction getCameraMovement() { return cameraMovement; }
    public InputAction getCameraZoom() { return cameraZoom; }

    /// <summary>
    /// Position du curseur dans la scène, recalculée à chaque appel : un clic traité avant
    /// l'Update de cette frame utilise ainsi la position actuelle et non celle de la frame précédente.
    /// </summary>
    public Vector2 getMousePos()
    {
        RefreshMousePos();
        return mousePos;
    }
    public InputAction getClick() { return click; }
    public InputAction getRightClick() { return rightClick; }
    public InputAction getTestButton() { return testButton; }


    // Initialisation des entrées
    private void Awake()
    {
        actions = new PlayerInputs();

        cameraMovement = actions.Player.cameraMovement;
        cameraZoom = actions.Player.cameraZoom;

        click = actions.Player.click;
        rightClick = actions.Player.rightClick;
        testButton = actions.Player.testButton;
    }
    // Activation des entrées
    private void OnEnable()
    {
        cameraMovement.Enable();
        cameraZoom.Enable();

        click.Enable();
        rightClick.Enable();
        testButton.Enable();
    }
    // Désactivation des entrées
    private void OnDisable()
    {
        cameraMovement.Disable();
        cameraZoom.Disable();

        click.Disable();
        rightClick.Disable();
        testButton.Disable();
    }

    private void Update()
    {
        RefreshMousePos();
    }

    // Position du curseur dans la scène Unity
    private void RefreshMousePos()
    {
        Camera camera = Camera.main;
        if (camera == null || Mouse.current == null) return;
        Vector2 screen = Mouse.current.position.ReadValue();
        // Sans écran (-nographics, simulateur du serveur), la souris vaut NaN : Unity écrirait une erreur à chaque image.
        if (float.IsNaN(screen.x) || float.IsNaN(screen.y)) return;
        mousePos = camera.ScreenToWorldPoint(screen);
    }

}
