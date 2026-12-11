using UnityEngine;

/// <summary>
/// Animation d'un bâtiment (visuel seul, ne change rien au combat) :
/// - repos : images en boucle (drapeaux, flammes, fumées, lueurs) ;
/// - 4 états selon les PV : bon état (75 % ou plus), abîmé (25 à 75 %), sur le point de s'effondrer (moins de 25 %,
///   avec fumée et flammes), détruit (ruine opaque) ; l'effondrement est joué au moment de la destruction
///   (le bâtiment s'écrase dans un nuage de poussière, ou explose pour une défense) ;
/// - tourelle (Canon, Mortier, Baliste) : 16 directions, tournée vers la cible, recul, éclair et fumée au tir,
///   variante « rechargement » après le tir ;
/// - attaque : herse de l'Arène qui se lève à chaque invocation, brasero embrasé tant qu'il est actif,
///   explosion de la bombe.
/// Les images viennent des planches de Tools/ArtGen/building_anim.py, câblées par le menu SAE
/// « Animer les bâtiments » (BuildingAnimationTool).
/// </summary>
public class BuildingVisual : MonoBehaviour
{
    public const int Good = 0, Damaged = 1, Critical = 2, Destroyed = 3;

    // Images de la planche d'effets (BuildingEffects.png), dans l'ordre.
    private const int FlashFrame = 0, SmokeFrame = 4, FlameFrame = 8, DebrisFrame = 12, RingFrame = 17, SparkFrame = 18;
    private static readonly int[] GateSequence = { 0, 1, 2, 2, 2, 2, 2, 1, 0 };

    [Header("Repos")]
    [Tooltip("Images de repos, état par état (bon, abîmé, critique), idleFrameCount images par état.")]
    [SerializeField] private Sprite[] idleFrames = new Sprite[0];
    [SerializeField, Min(1)] private int idleFrameCount = 1;
    [SerializeField, Min(0.1f)] private float idleFps = 6f;

    [Header("Attaque")]
    [Tooltip("Images d'attaque (herse de l'Arène, brasero embrasé), état par état, attackFrameCount images par état.")]
    [SerializeField] private Sprite[] attackFrames = new Sprite[0];
    [SerializeField, Min(0)] private int attackFrameCount;
    [SerializeField, Min(0.1f)] private float attackFps = 8f;

    [Header("Ruine")]
    [SerializeField] private Sprite rubble;
    [Tooltip("Une défense explose (éclair) ; les autres bâtiments s'effondrent dans la poussière.")]
    [SerializeField] private bool explodes;
    [SerializeField] private Color debrisColor = new Color(0.6f, 0.6f, 0.65f);

    [Header("Tourelle")]
    [Tooltip("Tourelle : état, puis variante (0 chargée, 1 après le tir), puis direction (k x 360/directions degrés).")]
    [SerializeField] private Sprite[] turretFrames = new Sprite[0];
    [SerializeField, Min(0)] private int turretDirections;
    [SerializeField, Min(1)] private int turretVariants = 1;
    [Tooltip("Bouche de la tourelle pour chaque direction, en coordonnées locales.")]
    [SerializeField] private Vector2[] muzzlePoints = new Vector2[0];
    [SerializeField] private float defaultAimAngle = 30f;
    [SerializeField, Min(0f)] private float recoilDistance = 0.08f;
    [SerializeField] private Color flashColor = new Color(1f, 0.85f, 0.55f);

    [Header("Effets")]
    [Tooltip("Planche d'effets : éclair x4, fumée x4, flamme x4, débris x4, carreau, anneau, étincelle.")]
    [SerializeField] private Sprite[] effects = new Sprite[0];

    private BuildingObject building;
    private DefenseBuilding defense;
    private TrapBuilding trap;
    private SpriteRenderer baseRenderer;
    private SpriteRenderer turretRenderer;
    private Transform collapsePiece;
    private float collapseTime = -1f;
    private float aimAngle;
    private float attackStart = -1f;
    private float recoilTimer;
    private float reloadTimer;
    private float nextSmoke;
    private float nextRing;
    private float phase;
    private bool wasRuined;
    private bool initialized;

    /// <summary>Vrai si le visuel affiche lui-même la ruine (le bâtiment ne doit pas s'assombrir).</summary>
    public bool HandlesRuin => rubble != null;
    /// <summary>État affiché : <see cref="Good"/>, <see cref="Damaged"/>, <see cref="Critical"/> ou <see cref="Destroyed"/>.</summary>
    public int CurrentState { get; private set; }
    /// <summary>Angle visé par la tourelle, en degrés (0 = droite, sens trigonométrique).</summary>
    public float AimAngle => aimAngle;
    /// <summary>Direction de la tourelle affichée (0..turretDirections-1).</summary>
    public int AimDirection => turretDirections > 0 ? DirectionIndex(aimAngle, turretDirections) : 0;
    public bool HasTurret => turretFrames.Length > 0 && turretDirections > 0;
    /// <summary>Vrai pendant l'effondrement.</summary>
    public bool IsCollapsing => collapsePiece != null;
    public SpriteRenderer Turret => turretRenderer;

    /// <summary>État de dégâts d'après les PV : 75 % ou plus = bon, 25 à 75 % = abîmé, moins de 25 % = critique.</summary>
    public static int DamageState(int hp, int maxHp)
    {
        if (maxHp <= 0) return Good;
        float ratio = (float)hp / maxHp;
        if (ratio >= 0.75f) return Good;
        if (ratio >= 0.25f) return Damaged;
        return Critical;
    }

    /// <summary>Direction la plus proche de l'angle (degrés), parmi <paramref name="count"/> directions.</summary>
    public static int DirectionIndex(float angle, int count)
    {
        if (count <= 0) return 0;
        float step = 360f / count;
        int index = Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / step);
        return ((index % count) + count) % count;
    }

    /// <summary>Remplit le visuel (outil éditeur et tests).</summary>
    public void Configure(Sprite[] idle, int idleCount, Sprite[] attack, int attackCount, Sprite ruin,
        Sprite[] turret, int directions, int variants, Vector2[] muzzles, Sprite[] effectSprites, Color debris,
        bool explodesOnDeath, Color flash)
    {
        idleFrames = idle ?? new Sprite[0];
        idleFrameCount = Mathf.Max(1, idleCount);
        attackFrames = attack ?? new Sprite[0];
        attackFrameCount = Mathf.Max(0, attackCount);
        rubble = ruin;
        turretFrames = turret ?? new Sprite[0];
        turretDirections = Mathf.Max(0, directions);
        turretVariants = Mathf.Max(1, variants);
        muzzlePoints = muzzles ?? new Vector2[0];
        effects = effectSprites ?? new Sprite[0];
        debrisColor = debris;
        explodes = explodesOnDeath;
        flashColor = flash;
        aimAngle = defaultAimAngle;
        if (initialized) EnsureTurret();
    }

    private void Awake() => Initialize();

    private void Initialize()
    {
        if (initialized) return;
        initialized = true;
        building = GetComponent<BuildingObject>();
        defense = building as DefenseBuilding;
        trap = building as TrapBuilding;
        baseRenderer = GetComponent<SpriteRenderer>();
        aimAngle = defaultAimAngle;
        phase = Rand(0f, 10f); // les bâtiments identiques ne bougent pas en même temps
        EnsureTurret();
    }

    /// <summary>Crée le rendu de la tourelle (en jeu seulement : rien n'est ajouté au prefab).</summary>
    private void EnsureTurret()
    {
        if (turretRenderer == null && HasTurret && baseRenderer != null && Application.isPlaying)
        {
            GameObject turretObject = new GameObject("Tourelle");
            turretObject.transform.SetParent(transform, false);
            turretRenderer = turretObject.AddComponent<SpriteRenderer>();
            turretRenderer.sortingLayerID = baseRenderer.sortingLayerID;
            turretRenderer.sortingOrder = baseRenderer.sortingOrder + 1;
        }
    }

    private void OnEnable()
    {
        Initialize();
        if (defense != null)
        {
            defense.Fired += HandleFired;
            defense.MuzzleResolver = ResolveMuzzle;
        }
        if (building is ArenaBuilding arena) arena.Summoned += HandleSummoned;
        if (trap != null) trap.Detonated += HandleDetonated;
        if (building != null) building.Restored += HandleRestored;
        wasRuined = building != null && building.IsRuined;
        Refresh();
    }

    private void OnDisable()
    {
        if (defense != null)
        {
            defense.Fired -= HandleFired;
            if (defense.MuzzleResolver == (System.Func<Combattant, Vector3>)ResolveMuzzle) defense.MuzzleResolver = null;
        }
        if (building is ArenaBuilding arena) arena.Summoned -= HandleSummoned;
        if (trap != null) trap.Detonated -= HandleDetonated;
        if (building != null) building.Restored -= HandleRestored;
        EndCollapse();
    }

    private void Update()
    {
        if (building == null) return;
        bool ruined = building.IsRuined;
        if (ruined && !wasRuined) StartCollapse();
        wasRuined = ruined;

        recoilTimer = Mathf.Max(0f, recoilTimer - Time.deltaTime);
        reloadTimer = Mathf.Max(0f, reloadTimer - Time.deltaTime);
        if (defense != null && !ruined) TrackTarget();
        Refresh();
        UpdateCollapse();
        UpdateAmbientEffects();
    }

    // ------------------------------------------------------------------
    // Affichage
    // ------------------------------------------------------------------

    private void Refresh()
    {
        if (building == null || baseRenderer == null) return;
        int states = Mathf.Max(1, idleFrames.Length / idleFrameCount);
        CurrentState = building.IsRuined ? Destroyed : DamageState(building.CurrentHealth, building.MaxHealth);
        int state = Mathf.Min(CurrentState, states - 1);

        if (CurrentState == Destroyed && rubble != null)
        {
            baseRenderer.sprite = rubble;
        }
        else
        {
            Sprite sprite = AttackSprite(state);
            if (sprite == null && idleFrames.Length > 0)
            {
                int frame = (int)((Time.time + phase) * idleFps) % idleFrameCount;
                sprite = idleFrames[Mathf.Min(idleFrames.Length - 1, state * idleFrameCount + frame)];
            }
            if (sprite != null) baseRenderer.sprite = sprite;
        }

        if (turretRenderer == null) return;
        bool showTurret = CurrentState != Destroyed && baseRenderer.enabled;
        turretRenderer.enabled = showTurret;
        if (!showTurret) return;
        int variant = turretVariants > 1 && reloadTimer > 0f ? 1 : 0;
        int index = (state * turretVariants + variant) * turretDirections + AimDirection;
        if (index < turretFrames.Length) turretRenderer.sprite = turretFrames[index];
        turretRenderer.color = baseRenderer.color;
        float kick = recoilTimer > 0f ? Mathf.Sin(recoilTimer / 0.25f * Mathf.PI * 0.5f) : 0f;
        Vector2 back = -AimVector() * recoilDistance * kick;
        turretRenderer.transform.localPosition = new Vector3(back.x, back.y, 0f);
    }

    /// <summary>Image d'attaque en cours (null : pas d'attaque) : herse de l'Arène, brasero allumé.</summary>
    private Sprite AttackSprite(int state)
    {
        if (attackFrameCount <= 0 || attackFrames.Length == 0) return null;
        int states = Mathf.Max(1, attackFrames.Length / attackFrameCount);
        int offset = Mathf.Min(state, states - 1) * attackFrameCount;
        if (trap != null)
        {
            if (!trap.IsActive) return null;
            int loop = (int)((Time.time + phase) * attackFps) % attackFrameCount;
            return attackFrames[offset + loop];
        }
        if (attackStart < 0f) return null;
        int step = (int)((Time.time - attackStart) * attackFps);
        if (step >= GateSequence.Length)
        {
            attackStart = -1f;
            return null;
        }
        return attackFrames[offset + Mathf.Min(attackFrameCount - 1, GateSequence[step])];
    }

    private Vector2 AimVector()
    {
        float radians = aimAngle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }

    /// <summary>Tourne la tourelle vers la cible (rotation rapide mais pas instantanée).</summary>
    private void TrackTarget()
    {
        Combattant target = defense.CurrentTarget;
        if (target == null || !target.IsAlive) return;
        float wanted = AngleTo(target);
        aimAngle = Mathf.MoveTowardsAngle(aimAngle, wanted, 540f * Time.deltaTime);
    }

    private float AngleTo(Combattant target)
    {
        Vector2 from = PivotWorld();
        Vector2 to = target.AimPoint;
        Vector2 delta = to - from;
        return delta.sqrMagnitude < 0.0001f ? aimAngle : Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
    }

    /// <summary>Pivot de la tourelle : la moyenne des bouches (centre de rotation), sinon le centre du bâtiment.</summary>
    private Vector2 PivotWorld()
    {
        if (muzzlePoints.Length == 0) return building.AimPoint;
        Vector2 sum = Vector2.zero;
        foreach (Vector2 point in muzzlePoints) sum += point;
        return transform.TransformPoint(sum / muzzlePoints.Length);
    }

    /// <summary>Bouche de la tourelle tournée vers la cible : point de départ des tirs.</summary>
    public Vector3 ResolveMuzzle(Combattant target)
    {
        if (target != null) aimAngle = AngleTo(target);
        if (muzzlePoints.Length == 0) return building.AimPoint;
        Vector2 local = muzzlePoints[AimDirection % muzzlePoints.Length];
        return transform.TransformPoint(local);
    }

    // ------------------------------------------------------------------
    // Événements de combat
    // ------------------------------------------------------------------

    private void HandleFired(DefenseBuilding shooter, Combattant target)
    {
        recoilTimer = 0.25f;
        if (turretVariants > 1) reloadTimer = Mathf.Min(shooter.GetAttackCooldown() * 0.6f, 1.5f);
        Vector3 mouth = ResolveMuzzle(target);
        Vector2 dir = AimVector();
        Spawn(FlashFrame, 4, mouth, flashColor, 0.2f, Vector3.zero, 0f, 0f, 0.7f, 1.1f);
        Spawn(SmokeFrame, 4, mouth + (Vector3)(dir * 0.15f), new Color(0.85f, 0.85f, 0.9f, 0.8f), 0.7f,
            new Vector3(dir.x * 0.4f, 0.5f, 0f), 0f, 0f, 0.4f, 0.9f);
    }

    private void HandleSummoned(ArenaBuilding arena, Combattant summon)
    {
        attackStart = Time.time;
        Vector3 gate = arena.SummonPoint + Vector3.up * 0.5f;
        for (int i = 0; i < 4; i++)
            Spawn(SmokeFrame, 4, gate + new Vector3(Rand(-0.5f, 0.5f), 0f, 0f), new Color(0.85f, 0.75f, 0.55f, 0.85f), 0.8f,
                new Vector3(Rand(-0.6f, 0.6f), 0.4f, 0f), 0f, 0f, 0.5f, 1.2f);
        Spawn(SparkFrame, 1, gate + Vector3.up * 0.4f, new Color(1f, 0.9f, 0.5f), 0.4f, Vector3.up * 0.5f, 0f, 90f, 0.8f, 1.4f);
    }

    private void HandleDetonated(TrapBuilding detonated)
    {
        Vector3 center = detonated.AimPoint;
        if (detonated is FrostBrazierBuilding brazier)
        {
            float size = brazier.GetFrostRadius() * 2f;
            Spawn(RingFrame, 1, center, new Color(0.6f, 0.9f, 1f, 0.9f), 0.5f, Vector3.zero, 0f, 0f, 0.4f, size);
            for (int i = 0; i < 10; i++)
            {
                Vector2 dir = RandomCircle().normalized;
                Spawn(SparkFrame, 1, center, new Color(0.75f, 0.95f, 1f), 0.6f, dir * Rand(1.5f, 3f), 0f, 120f, 0.35f, 0.1f);
            }
            return;
        }
        Spawn(FlashFrame, 4, center, new Color(1f, 0.75f, 0.4f), 0.3f, Vector3.zero, 0f, 0f, 1.2f, 2.4f);
        for (int i = 0; i < 6; i++)
            Spawn(SmokeFrame, 4, center, new Color(0.35f, 0.33f, 0.32f, 0.9f), 0.9f,
                RandomCircle() * 1.2f + Vector2.up * 0.4f, 0f, 0f, 0.6f, 1.4f);
        SpawnDebris(center, 8, new Color(0.25f, 0.25f, 0.28f), 1f);
    }

    private void HandleRestored(BuildingObject restored)
    {
        EndCollapse();
        wasRuined = false;
        attackStart = -1f;
        recoilTimer = reloadTimer = 0f;
        aimAngle = defaultAimAngle;
        Refresh();
    }

    // ------------------------------------------------------------------
    // Effondrement
    // ------------------------------------------------------------------

    private const float CollapseDuration = 0.6f;

    private void StartCollapse()
    {
        if (baseRenderer == null || !baseRenderer.enabled) return;
        EndCollapse();
        Vector2Int size = building.GetSize();
        float width = Mathf.Max(1, size.x);

        // Le bâtiment debout s'écrase sur sa base (pivot en bas) pendant que la ruine apparaît dessous.
        GameObject piece = new GameObject("Effondrement");
        piece.transform.SetParent(transform, false);
        SpriteRenderer pieceRenderer = piece.AddComponent<SpriteRenderer>();
        pieceRenderer.sprite = baseRenderer.sprite;
        pieceRenderer.sortingLayerID = baseRenderer.sortingLayerID;
        pieceRenderer.sortingOrder = baseRenderer.sortingOrder + 2;
        if (turretRenderer != null && turretRenderer.enabled)
        {
            SpriteRenderer top = new GameObject("Tourelle").AddComponent<SpriteRenderer>();
            top.transform.SetParent(piece.transform, false);
            top.sprite = turretRenderer.sprite;
            top.sortingLayerID = baseRenderer.sortingLayerID;
            top.sortingOrder = baseRenderer.sortingOrder + 3;
        }
        collapsePiece = piece.transform;
        collapseTime = 0f;

        Bounds bounds = building.VisualBounds;
        Vector3 bottom = new Vector3(bounds.center.x, bounds.min.y + 0.2f, 0f);
        Color dust = new Color(0.78f, 0.7f, 0.58f, 0.9f);
        int puffs = Mathf.RoundToInt(4 + width * 3);
        for (int i = 0; i < puffs; i++)
        {
            float x = Rand(-0.5f, 0.5f) * width;
            Spawn(SmokeFrame, 4, bottom + new Vector3(x, Rand(0f, 0.4f), 0f), dust, Rand(0.8f, 1.2f),
                new Vector3(x * 0.8f, Rand(0.3f, 0.9f), 0f), 0f, 0f, 0.5f * Mathf.Sqrt(width), 1.4f * Mathf.Sqrt(width));
        }
        SpawnDebris(bounds.center, Mathf.RoundToInt(6 + width * 3), debrisColor, width);

        if (explodes)
        {
            Spawn(FlashFrame, 4, bounds.center, flashColor, 0.35f, Vector3.zero, 0f, 0f, 1f * width, 2.2f * width);
            for (int i = 0; i < 4; i++)
                Spawn(SmokeFrame, 4, bounds.center, new Color(0.3f, 0.28f, 0.3f, 0.9f), 1.1f,
                    RandomCircle() * 0.8f + Vector2.up * 0.8f, 0f, 0f, 0.6f * width, 1.6f * width);
        }
    }

    private void UpdateCollapse()
    {
        if (collapsePiece == null) return;
        collapseTime += Time.deltaTime;
        float t = Mathf.Clamp01(collapseTime / CollapseDuration);
        float fall = t * t;
        collapsePiece.localScale = new Vector3(1f + 0.08f * fall, Mathf.Lerp(1f, 0.08f, fall), 1f);
        collapsePiece.localPosition = new Vector3(Mathf.Sin(collapseTime * 70f) * 0.05f * (1f - t), 0f, 0f);
        if (t >= 1f) EndCollapse();
    }

    private void EndCollapse()
    {
        if (collapsePiece != null) Destroy(collapsePiece.gameObject);
        collapsePiece = null;
    }

    // ------------------------------------------------------------------
    // Effets d'ambiance : fumée et flammes d'un bâtiment presque détruit, givre du brasero allumé
    // ------------------------------------------------------------------

    private void UpdateAmbientEffects()
    {
        if (effects.Length == 0 || baseRenderer == null || !baseRenderer.enabled) return;
        if (trap is FrostBrazierBuilding brazier && brazier.IsActive && Time.time >= nextRing)
        {
            nextRing = Time.time + 0.7f;
            Spawn(RingFrame, 1, brazier.AimPoint, new Color(0.6f, 0.9f, 1f, 0.55f), 0.9f, Vector3.zero, 0f, 0f,
                brazier.GetFrostRadius() * 0.6f, brazier.GetFrostRadius() * 2f);
        }

        if (CurrentState != Critical && CurrentState != Damaged) return;
        if (Time.time < nextSmoke) return;
        bool critical = CurrentState == Critical;
        nextSmoke = Time.time + (critical ? Rand(0.25f, 0.5f) : Rand(1.2f, 2f));
        Bounds bounds = building.VisualBounds;
        Vector2Int size = building.GetSize();
        float scale = Mathf.Sqrt(Mathf.Max(1, size.x));
        Vector3 point = new Vector3(Rand(bounds.min.x + 0.15f, bounds.max.x - 0.15f),
            Rand(bounds.min.y + bounds.size.y * 0.3f, bounds.max.y), 0f);
        Spawn(SmokeFrame, 4, point, critical ? new Color(0.25f, 0.24f, 0.26f, 0.85f) : new Color(0.55f, 0.55f, 0.58f, 0.6f),
            1.4f, new Vector3(Rand(-0.1f, 0.1f), 0.6f, 0f), 0f, 0f, 0.35f * scale, 0.9f * scale);
        if (critical && Rand(0f, 1f) < 0.6f)
            Spawn(FlameFrame, 4, point + Vector3.down * 0.1f, Color.white, 0.6f, Vector3.up * 0.1f, 0f, 0f, 0.45f * scale, 0.5f * scale,
                baseRenderer.sortingOrder + 4, false);
    }

    private void SpawnDebris(Vector3 center, int count, Color color, float width)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 velocity = new Vector3(Rand(-1.6f, 1.6f) * Mathf.Sqrt(width), Rand(2f, 4f), 0f);
            Spawn(DebrisFrame + Rand(0, 4), 1, center + new Vector3(Rand(-0.3f, 0.3f) * width, 0f, 0f), color,
                Rand(0.6f, 0.9f), velocity, 9f, Rand(-540f, 540f), Rand(0.4f, 0.7f), 0.3f);
        }
    }

    // Hasard propre au visuel : ne touche pas UnityEngine.Random, dont la simulation en ligne peut dépendre.
    private static readonly System.Random visualRandom = new System.Random(12345);

    private static float Rand(float min, float max) => min + (float)visualRandom.NextDouble() * (max - min);

    private static int Rand(int min, int max) => visualRandom.Next(min, max);

    private static Vector2 RandomCircle()
    {
        float angle = Rand(0f, Mathf.PI * 2f);
        float radius = Mathf.Sqrt(Rand(0f, 1f));
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
    }

    private void Spawn(int first, int count, Vector3 position, Color color, float lifetime, Vector3 velocity,
        float gravity, float spin, float startScale, float endScale, int sortingOrder = 45, bool fade = true)
    {
        if (effects.Length < first + count || Application.isBatchMode) return; // pas d'effets sur le simulateur
        Sprite[] frames = new Sprite[count];
        for (int i = 0; i < count; i++) frames[i] = effects[first + i];
        EffectParticle.Spawn(frames, position, color, lifetime, velocity, gravity, spin, startScale, endScale, sortingOrder, fade);
    }
}
