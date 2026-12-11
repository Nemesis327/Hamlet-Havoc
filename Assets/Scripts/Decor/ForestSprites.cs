using System;
using UnityEngine;

/// <summary>Tous les sprites de la forêt, câblés par SAE > Installer la forêt.</summary>
[Serializable]
public class ForestSprites
{
    public Sprite floor;
    public ForestPlant[] trees = new ForestPlant[0];
    public ForestPlant[] bushes = new ForestPlant[0];
    [Tooltip("Décors debout, cachés par les arbres placés devant (fougères, champignons, souches...).")]
    public Sprite[] standing = new Sprite[0];
    [Tooltip("Décors à plat sur le sol (fleurs, rochers, troncs couchés...).")]
    public Sprite[] ground = new Sprite[0];
    [Tooltip("Mares, avec les images du reflet de l'eau.")]
    public ForestPlant[] ponds = new ForestPlant[0];
    public Sprite[] path = new Sprite[0];
    public Sprite[] pathEdge = new Sprite[0];
    public Sprite signpost;
    public Sprite[] lantern = new Sprite[0];
    public Sprite glow;
    public ForestPlant[] butterflies = new ForestPlant[0];
    public Sprite shadow;
    public Sprite[] firefly = new Sprite[0];
    public Sprite edge;
}
