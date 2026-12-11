using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plombier :
/// - attaque uniquement les bâtiments ennemis avec sa clé à molette ;
/// - utilise le pathfinding existant pour rejoindre les bâtiments ;
/// - ne détruit pas les WallBuilding pour passer ;
/// - construit un Tuyau lorsqu'aucun bâtiment ennemi n'est accessible
///   par le chemin normal ;
/// - plusieurs Plombiers peuvent participer à la construction ;
/// - après 2 secondes de construction, les participants passent sous terre.
/// </summary>
public class Plombier : UnitObject
{
    [Header("Tuyau")]
    [SerializeField] private Tuyau tuyauPrefab;
    [SerializeField] private Transform mapCenter;

    [Tooltip("Distance entre le rempart et l'entrée du tuyau.")]
    [SerializeField, Min(0.1f)]
    private float wallBuildDistance = 3f;

    [Tooltip("Distance entre le rempart et la sortie du tuyau.")]
    [SerializeField, Min(0.1f)]
    private float enemySideDistance = 2f;

    [Tooltip("Rayon dans lequel un bâtiment à une extrémité du tuyau s'effondre.")]
    [SerializeField, Min(0.1f)]
    private float endpointBuildingRadius = 0.75f;

    [Header("Construction")]
    [SerializeField, Min(0.1f)]
    private float baseConstructionTime = 10f;

    [SerializeField, Min(0.1f)]
    private float constructionTimeReductionPerBuilder = 2f;

    [SerializeField, Min(0.1f)]
    private float minimumConstructionTime = 2f;

    [SerializeField, Min(0f)]
    private float undergroundDelay = 2f;

    [Header("Coopération")]
    [SerializeField, Min(0.1f)]
    private float builderJoinDistance = 2f;

    private static WallBuilding constructionWall;
    private static readonly List<Plombier> builders =
        new List<Plombier>();

    private static float constructionTimer;
    private static Plombier constructionController;

    private bool isUnderground;

    private SpriteRenderer[] spriteRenderers;

    // ============================================================
    // PROPRIÉTÉS
    // ============================================================

    /// <summary>
    /// Un Plombier sous terre ne peut plus être ciblé.
    /// </summary>
    public override bool IsTargetable =>
        !isUnderground && base.IsTargetable;

    // ============================================================
    // INITIALISATION
    // ============================================================

    protected override void Awake()
    {
        base.Awake();

        spriteRenderers =
            GetComponentsInChildren<SpriteRenderer>(true);
    }

    // ============================================================
    // UPDATE
    // ============================================================

    protected override void Update()
    {
        if (IsDead())
            return;

        CleanupConstruction();

        if (!CombatState.IsActive)
            return;

        // UnitObject.Behaviour() gère :
        // - la sélection de Target ;
        // - le déplacement ;
        // - l'attaque.
        //
        // Le Plombier intercepte simplement l'attaque d'un mur
        // dans Attack() pour construire un tuyau à la place.
        base.Update();

        if (constructionWall != null &&
            builders.Contains(this))
        {
            if (constructionController == this)
                constructionTimer += Time.deltaTime;

            UpdateUndergroundState();

            if (constructionTimer >= GetConstructionDuration())
                FinishConstruction();
        }
    }

    // ============================================================
    // CIBLAGE
    // ============================================================

    /// <summary>
    /// Le Plombier cherche un bâtiment ennemi.
    ///
    /// Priorité :
    /// 1. bâtiment accessible selon le pathfinding ;
    /// 2. si aucun bâtiment n'est accessible, un mur à traverser
    ///    pour construire un tuyau.
    /// </summary>
    protected override Combattant FindTarget()
    {
        IPathfinder pathfinder =
            PathfinderLocator.Current;

        // --------------------------------------------------------
        // 1. Cherche le bâtiment ennemi accessible le plus proche
        //    selon le pathfinding.
        // --------------------------------------------------------

        if (pathfinder != null)
        {
            BuildingObject reachableBuilding =
                pathfinder.FindClosestBuildingByPath(
                    this,
                    false
                );

            if (reachableBuilding != null &&
                IsValidTarget(reachableBuilding))
            {
                return reachableBuilding;
            }
        }

        // --------------------------------------------------------
        // 2. Aucun bâtiment accessible.
        //
        // On cherche un rempart ennemi afin de pouvoir construire
        // un tuyau.
        // --------------------------------------------------------

        return FindClosestEnemy(
            c => c is WallBuilding
        ) as WallBuilding;
    }

    // ============================================================
    // COMPORTEMENT
    // ============================================================

    public override void Behaviour()
    {
        if (isUnderground)
            return;

        // Si une construction est déjà en cours, les Plombiers
        // alliés proches peuvent la rejoindre.
        if (constructionWall != null)
        {
            HandleConstruction();
            return;
        }

        // IMPORTANT :
        // UnitObject.Behaviour() doit être appelé afin qu'il puisse
        // choisir et mettre à jour Target via FindTarget().
        //
        // Si Target est un bâtiment normal :
        // -> déplacement + attaque normaux.
        //
        // Si Target est un WallBuilding :
        // -> Attack() intercepte le mur et lance la construction.
        base.Behaviour();
    }

    // ============================================================
    // CONSTRUCTION
    // ============================================================

    private void HandleConstruction()
    {
        if (constructionWall == null ||
            !constructionWall.IsAlive)
        {
            CancelConstruction();
            return;
        }

        // Un Plombier qui n'est pas encore participant peut rejoindre.
        if (!builders.Contains(this))
        {
            if (TeamId != constructionWall.TeamId)
                return;

            float distance =
                constructionWall.DistanceFrom(AimPoint);

            if (distance <= builderJoinDistance)
            {
                JoinConstruction();
            }

            return;
        }

        // Une fois sous terre, il ne bouge plus.
        if (isUnderground)
            return;

        // Le Plombier rejoint le point de construction.
        float distanceToWall =
            constructionWall.DistanceFrom(AimPoint);

        if (distanceToWall > wallBuildDistance)
        {
            MoveTowards(constructionWall);
        }
    }

    private void StartConstruction(
        WallBuilding wall)
    {
        if (wall == null ||
            !wall.IsAlive)
        {
            return;
        }

        if (Tuyau.ActivePipe != null)
            return;

        if (constructionWall != null)
            return;

        constructionWall = wall;

        builders.Clear();

        constructionTimer = 0f;
        constructionController = this;

        builders.Add(this);

        UpdateUndergroundState();

        Debug.Log(
            GetName() +
            " commence la construction d'un tuyau."
        );
    }

    private void JoinConstruction()
    {
        if (constructionWall == null ||
            !constructionWall.IsAlive)
        {
            return;
        }

        if (builders.Contains(this))
            return;

        if (TeamId != constructionWall.TeamId)
            return;

        if (constructionWall.DistanceFrom(AimPoint) >
            builderJoinDistance)
        {
            return;
        }

        builders.Add(this);

        Debug.Log(
            GetName() +
            " rejoint la construction du tuyau."
        );
    }

    // ============================================================
    // TEMPS DE CONSTRUCTION
    // ============================================================

    private float GetConstructionDuration()
    {
        int additionalBuilders =
            Mathf.Max(0, builders.Count - 1);

        return Mathf.Max(
            minimumConstructionTime,
            baseConstructionTime -
            additionalBuilders *
            constructionTimeReductionPerBuilder
        );
    }

    // ============================================================
    // SOUS TERRE
    // ============================================================

    private void UpdateUndergroundState()
    {
        bool shouldBeUnderground =
            constructionWall != null &&
            builders.Contains(this) &&
            constructionTimer >= undergroundDelay;

        if (shouldBeUnderground == isUnderground)
            return;

        isUnderground = shouldBeUnderground;

        RefreshVisibility();
    }

    private void RefreshVisibility()
    {
        if (spriteRenderers == null)
            return;

        bool visible = !isUnderground;

        foreach (SpriteRenderer renderer in spriteRenderers)
        {
            if (renderer != null)
                renderer.enabled = visible;
        }
    }

    // ============================================================
    // FIN DE CONSTRUCTION
    // ============================================================

    private void FinishConstruction()
    {
        if (constructionWall == null ||
            !constructionWall.IsAlive ||
            tuyauPrefab == null)
        {
            CancelConstruction();
            return;
        }

        if (Tuyau.ActivePipe != null)
        {
            CancelConstruction();
            return;
        }

        Vector2 wallPosition =
            constructionWall.AimPoint;

        Vector2 direction;

        if (mapCenter != null)
        {
            direction =
                (
                    wallPosition -
                    (Vector2)mapCenter.position
                ).normalized;
        }
        else
        {
            // Sécurité si le centre de la carte n'est pas renseigné.
            direction = Vector2.right;
        }

        if (direction.sqrMagnitude < 0.001f)
            direction = Vector2.right;

        // Entrée : 3 unités du côté du Plombier.
        Vector2 entryPoint =
            wallPosition -
            direction *
            wallBuildDistance;

        // Sortie : 2 unités du côté ennemi.
        Vector2 exitPoint =
            wallPosition +
            direction *
            enemySideDistance;

        // Seuls les bâtiments directement aux extrémités
        // du tuyau s'effondrent.
        DestroyBuildingsAtEndpoint(
            entryPoint,
            constructionWall
        );

        DestroyBuildingsAtEndpoint(
            exitPoint,
            constructionWall
        );

        Tuyau pipe =
            Instantiate(
                tuyauPrefab,
                (entryPoint + exitPoint) * 0.5f,
                Quaternion.identity
            );

        pipe.Initialize(
            TeamId,
            entryPoint,
            exitPoint
        );

        Debug.Log(
            "Tuyau construit entre " +
            entryPoint +
            " et " +
            exitPoint
        );

        RevealBuilders();

        ClearConstruction();
    }

    // ============================================================
    // DESTRUCTION DES BÂTIMENTS AUX EXTRÉMITÉS
    // ============================================================

    private void DestroyBuildingsAtEndpoint(
        Vector2 point,
        BuildingObject excludedBuilding)
    {
        List<Combattant> all =
            new List<Combattant>(
                Combattant.All
            );

        foreach (Combattant combattant in all)
        {
            if (!(combattant is BuildingObject building))
                continue;

            if (building == null ||
                building == excludedBuilding ||
                building is Tuyau ||
                !building.IsAlive)
            {
                continue;
            }

            if (building.DistanceFrom(point) >
                endpointBuildingRadius)
            {
                continue;
            }

            building.TakeDamage(999999);
        }
    }

    // ============================================================
    // DÉGÂTS
    // ============================================================

    public override void TakeDamage(int damage)
    {
        // Une fois sous terre, le Plombier est totalement intouchable.
        if (isUnderground)
            return;

        base.TakeDamage(damage);
    }

    // ============================================================
    // ATTAQUE
    // ============================================================

    protected override void Attack(
        Combattant attackTarget)
    {
        if (attackTarget == null ||
            !attackTarget.IsAlive)
        {
            return;
        }

        // --------------------------------------------------------
        // Cas particulier : le Plombier arrive devant un mur.
        //
        // Il ne doit PAS infliger de dégâts au mur.
        // Il commence à construire son tuyau.
        // --------------------------------------------------------

        if (attackTarget is WallBuilding wall)
        {
            if (Tuyau.ActivePipe != null)
                return;

            StartConstruction(wall);
            return;
        }

        // --------------------------------------------------------
        // Le Plombier ne frappe que les bâtiments.
        // --------------------------------------------------------

        if (!(attackTarget is BuildingObject))
            return;

        if (!IsInRange(attackTarget))
            return;

        int damage =
            GetAtkOnBuilding();

        attackTarget.TakeDamage(damage);

        Debug.Log(
            GetName() +
            " attaque " +
            attackTarget.GetName() +
            " avec sa clé à molette."
        );
    }

    // ============================================================
    // NETTOYAGE DE LA CONSTRUCTION
    // ============================================================

    private void CleanupConstruction()
    {
        if (constructionWall != null &&
            !constructionWall.IsAlive)
        {
            CancelConstruction();
            return;
        }

        for (int i = builders.Count - 1; i >= 0; i--)
        {
            Plombier builder = builders[i];

            if (builder == null ||
                builder.IsDead())
            {
                builders.RemoveAt(i);
            }
        }

        if (builders.Count == 0)
        {
            ClearConstruction();
            return;
        }

        if (constructionController == null ||
            !builders.Contains(constructionController))
        {
            constructionController = builders[0];
        }
    }

    private void CancelConstruction()
    {
        RevealBuilders();
        ClearConstruction();
    }

    private void RevealBuilders()
    {
        foreach (Plombier builder in builders)
        {
            if (builder == null)
                continue;

            builder.isUnderground = false;
            builder.RefreshVisibility();
        }
    }

    private void ClearConstruction()
    {
        constructionWall = null;
        constructionTimer = 0f;
        constructionController = null;
        builders.Clear();
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        passives.Add(InfoLine.Passive(InfoIcon.Pipe, "Creuse un tuyau sous les remparts", InfoLine.Seconds(baseConstructionTime)));
        passives.Add(InfoLine.Passive(InfoIcon.Hidden, "Passe sous terre par son tuyau"));
        base.FillPassives(passives);
    }
}
