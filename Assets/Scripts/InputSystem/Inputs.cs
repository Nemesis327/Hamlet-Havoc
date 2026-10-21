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

    public Vector2 getMousePos() { return mousePos; }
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
        // Position du curseur dans la scène Unity
        mousePos = Camera.main
            .ScreenToWorldPoint(Mouse.current.position.ReadValue());
    }

}
