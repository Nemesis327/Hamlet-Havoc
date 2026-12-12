using System;
using UnityEngine;

/// <summary>Une sorte d'arbre, de buisson ou d'élément animé de la forêt : ses images et sa fréquence.</summary>
[Serializable]
public class ForestPlant
{
    [Tooltip("Images de l'animation (pour les plantes : de penché à gauche à penché à droite).")]
    public Sprite[] frames;
    [Tooltip("Fréquence relative : plus l'arbre est grand, plus elle est faible.")]
    [Min(0f)] public float weight = 1f;
    [Tooltip("Conifère : plus présent dans les zones de sapins, moins dans celles de feuillus.")]
    public bool conifer;
}
