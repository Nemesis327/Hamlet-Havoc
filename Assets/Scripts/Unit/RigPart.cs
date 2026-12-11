using System;
using UnityEngine;

/// <summary>Rôle d'un morceau d'unité animée : décide comment <see cref="UnitRig"/> le fait bouger.</summary>
public enum RigRole
{
    Torso,
    Body,
    Weapon,
    Shield,
    FrontLeg,
    BackLeg,
    Cape,
    SlashEffect,
    HaloEffect,
}

/// <summary>Un morceau d'unité animée, posé sur son articulation.</summary>
[Serializable]
public class RigPart
{
    public RigRole role;
    public Transform transform;
    public SpriteRenderer renderer;
}

/// <summary>Façon dont une unité animée attaque (voir <see cref="UnitRig"/>).</summary>
public enum AttackStyle
{
    Swing,
    Bow,
    Throw,
    Thrust,
    Cast,
}
