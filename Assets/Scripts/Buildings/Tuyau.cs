using UnityEngine;

/// <summary>
/// Tuyau construit par le Plombier.
/// Sert de raccourci entre deux points de la carte.
/// </summary>
public class Tuyau : BuildingObject
{
    private static Tuyau activePipe;

    private Vector2 entryPoint;
    private Vector2 exitPoint;

    public static Tuyau ActivePipe => activePipe;

    public Vector2 EntryPoint => entryPoint;
    public Vector2 ExitPoint => exitPoint;

    public override string CategoryLabel => "Tuyau";
    public override bool CountsForScore => false;

    // Un tuyau en ruine ne doit plus pouvoir être utilisé ou ciblé.
    public override bool IsTargetable => !IsRuined;

    protected override void Awake()
    {
        base.Awake();

        if (activePipe == null)
            activePipe = this;
    }

    /// <summary>
    /// Initialise les deux extrémités du tuyau.
    /// </summary>
    public void Initialize(int team, Vector2 entry, Vector2 exit)
    {
        SetTeamId(team);

        entryPoint = entry;
        exitPoint = exit;

        // Le GameObject est placé au milieu du tuyau.
        transform.position = (entry + exit) * 0.5f;
    }

    public Vector2 GetClosestPoint(Vector2 position)
    {
        float entryDistance = Vector2.Distance(position, entryPoint);
        float exitDistance = Vector2.Distance(position, exitPoint);

        return entryDistance <= exitDistance ? entryPoint : exitPoint;
    }

    public Vector2 GetOtherPoint(Vector2 point)
    {
        float entryDistance = Vector2.Distance(point, entryPoint);
        float exitDistance = Vector2.Distance(point, exitPoint);

        return entryDistance <= exitDistance ? exitPoint : entryPoint;
    }

    public override void Behaviour()
    {
        // Le tuyau n'a pas de comportement autonome.
    }

    /// <summary>
    /// À la prochaine manche, le tuyau doit disparaître
    /// au lieu d'être restauré comme un bâtiment classique.
    /// </summary>
    public override void Restore()
    {
        if (activePipe == this)
            activePipe = null;

        if (Application.isPlaying)
            Destroy(gameObject);
        else
            DestroyImmediate(gameObject);
    }

    protected override void OnDestroy()
    {
        if (activePipe == this)
            activePipe = null;

        base.OnDestroy();
    }
}