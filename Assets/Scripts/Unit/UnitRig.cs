using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Anime une unité découpée en morceaux (corps, arme, bouclier, jambes, cape) d'après l'état donné par
/// <see cref="UnitAnimator"/> : repos, marche, attaque, dégâts reçus, mort et réanimation.
/// Le dessin reste celui de l'image d'origine ; seuls les morceaux bougent autour de leurs articulations.
/// Purement visuel : le ciblage passe par le collider de l'unité, que l'animation ne touche pas.
/// </summary>
[RequireComponent(typeof(UnitAnimator))]
public class UnitRig : MonoBehaviour
{
    [Tooltip("Racine des morceaux (retournée quand l'unité regarde à gauche).")]
    [SerializeField] private Transform rigRoot;
    [SerializeField] private RigPart[] parts = new RigPart[0];
    [Tooltip("Hauteur de l'unité dans le repère des morceaux : les mouvements y sont proportionnels.")]
    [SerializeField, Min(0.01f)] private float height = 4f;
    [Tooltip("Point du sol (repère des morceaux) autour duquel l'unité bascule en tombant.")]
    [SerializeField] private Vector2 fallPivot = new Vector2(-0.4f, -1.9f);

    [Header("Marche")]
    [SerializeField, Min(0.1f)] private float stepsPerSecond = 1.7f;
    [Tooltip("Rotation de la jambe par fraction de hauteur avancée (petite : la jambe reste presque droite).")]
    [SerializeField] private float legSwing = 120f;
    [Tooltip("Hauteur à laquelle le pied se lève, en fraction de la hauteur de l'unité.")]
    [SerializeField, Min(0f)] private float stepHeight = 0.065f;
    [Tooltip("Longueur d'un demi-pas, en fraction de la hauteur de l'unité.")]
    [SerializeField, Min(0f)] private float stepLength = 0.035f;

    [Header("Attaque")]
    [Tooltip("Swing : coup circulaire (épée, clé). Bow : tir à l'arc. Throw : lancer. Thrust : piqûre. Cast : sort au bâton.")]
    [SerializeField] private AttackStyle attackStyle = AttackStyle.Swing;
    [Tooltip("Lancer : angle du bras à l'armé (positif = vers l'arrière) puis à la fin du geste.")]
    [SerializeField] private float throwWindup = 40f;
    [SerializeField] private float throwSwing = -60f;
    [Tooltip("Piqûre : avancée de l'arme (fraction de la hauteur). Petite si seule la main est découpée.")]
    [SerializeField, Min(0f)] private float thrustReach = 0.05f;
    [Tooltip("Centre de l'arc décrit par la main, par rapport à la main au repos (fraction de la hauteur) : devant le corps.")]
    [SerializeField] private Vector2 arcCenter = new Vector2(0.635f, 0.082f);
    [Tooltip("Rayon de l'arc décrit par la main (fraction de la hauteur).")]
    [SerializeField, Min(0f)] private float arcRadius = 0.25f;
    [Tooltip("Angle de la main sur l'arc au début du coup (en haut) et à la fin (en bas, devant), en degrés.")]
    [SerializeField] private float arcStart = 105f;
    [SerializeField] private float arcEnd = -35f;
    [Tooltip("Direction de la lame au repos, depuis la main (degrés).")]
    [SerializeField] private float bladeAngle = 72f;
    [Tooltip("Ordre d'affichage de l'arme quand elle passe derrière le corps (armé et retour).")]
    [SerializeField] private int weaponBehindOrder = 22;
    [Tooltip("Avancée du corps pendant le coup, en fraction de la hauteur.")]
    [SerializeField] private float lunge = 0.06f;

    [Header("Dégâts, mort, réanimation")]
    [SerializeField, Min(0.01f)] private float hurtDuration = 0.3f;
    [SerializeField] private Color hurtTint = new Color(1f, 0.35f, 0.35f, 1f);
    [SerializeField] private Color corpseTint = new Color(0.55f, 0.55f, 0.62f, 1f);
    [SerializeField] private Color reviveTint = new Color(1f, 0.93f, 0.7f, 1f);
    [SerializeField] private float fallAngle = 82f;

    private struct Rest
    {
        public Vector3 position;
        public float angle;
        public Vector3 scale;
    }

    private struct Pose
    {
        public Vector2 offset;
        public float angle;
    }

    private UnitAnimator states;
    private readonly Dictionary<RigRole, RigPart> byRole = new Dictionary<RigRole, RigPart>();
    private readonly Dictionary<RigPart, Rest> rest = new Dictionary<RigPart, Rest>();
    private readonly Dictionary<RigRole, Pose> pose = new Dictionary<RigRole, Pose>();
    private Vector3 rootPosition;
    private Vector3 rootScale;
    private float deathTint;
    private bool weaponBehind;
    private int weaponOrder = int.MinValue;
    private string lastState;
    private bool attackFromCharge;

    /// <summary>Câblage par l'outil éditeur.</summary>
    public void Configure(Transform root, RigPart[] rigParts, float rigHeight, Vector2 pivot)
    {
        rigRoot = root;
        parts = rigParts;
        height = rigHeight;
        fallPivot = pivot;
    }

    private void Awake()
    {
        states = GetComponent<UnitAnimator>();
        if (rigRoot == null) return;
        rootPosition = rigRoot.localPosition;
        rootScale = new Vector3(Mathf.Abs(rigRoot.localScale.x), rigRoot.localScale.y, rigRoot.localScale.z);
        foreach (RigPart part in parts)
        {
            if (part == null || part.transform == null) continue;
            byRole[part.role] = part;
            rest[part] = new Rest
            {
                position = part.transform.localPosition,
                angle = part.transform.localEulerAngles.z,
                scale = part.transform.localScale,
            };
        }
        SetAlpha(RigRole.SlashEffect, 0f);
        SetAlpha(RigRole.HaloEffect, 0f);
    }

    private void LateUpdate()
    {
        if (rigRoot == null || states == null) return;
        pose.Clear();
        weaponBehind = false;
        if (states.Current != lastState)
        {
            // Un coup qui suit une charge part de l'arme déjà levée (pas de retour au repos entre les deux).
            attackFromCharge = states.Current == UnitAnimator.Attack && lastState == UnitAnimator.Charge;
            lastState = states.Current;
        }
        float t = states.StateTime;
        float rootAngle = 0f;
        Color tint = Color.white;
        float slash = 0f;
        float halo = 0f;

        switch (states.Current)
        {
            case UnitAnimator.Walk:
                Walk(t);
                break;
            case UnitAnimator.Attack:
                slash = AttackByStyle(t / Mathf.Max(0.05f, states.StateDuration));
                break;
            case UnitAnimator.Charge:
                Charge(t);
                break;
            case UnitAnimator.Death:
                rootAngle = Death(t);
                break;
            case UnitAnimator.Revive:
                rootAngle = Revive(t / Mathf.Max(0.05f, states.StateDuration), out halo, out tint);
                break;
            default:
                Idle(Time.time);
                break;
        }

        bool dead = states.Current == UnitAnimator.Death;
        if (dead)
        {
            // Le corps grisonne peu à peu une fois à terre.
            deathTint = Mathf.Clamp01((t - 0.6f) / 1f);
            tint = Color.Lerp(Color.white, corpseTint, deathTint);
        }
        else if (states.TimeSinceHurt < hurtDuration)
        {
            float k = 1f - states.TimeSinceHurt / hurtDuration;
            k *= k;
            Add(RigRole.Torso, new Vector2(-0.035f * height * k, 0f), 6f * k);
            tint *= Color.Lerp(Color.white, hurtTint, k);
        }

        Apply(rootAngle, tint, slash, halo);
    }

    // ------------------------------------------------------------------ états

    private void Idle(float time)
    {
        float breathe = Mathf.Sin(time * Mathf.PI * 2f / 1.8f);
        Add(RigRole.Torso, new Vector2(0f, breathe * 0.008f * height), 0f);
        Add(RigRole.Weapon, Vector2.zero, breathe * 2f);
        Add(RigRole.Shield, Vector2.zero, -breathe * 1f);
        Add(RigRole.Cape, Vector2.zero, Mathf.Sin(time * Mathf.PI * 2f / 2.4f) * 2.5f);
    }

    private void Walk(float t)
    {
        // Un cycle = deux pas : pied avant, puis pied arrière.
        float p = t * Mathf.PI * stepsPerSecond;
        Step(RigRole.FrontLeg, p);
        Step(RigRole.BackLeg, p + Mathf.PI);

        // Le corps monte quand un pied est en l'air, redescend quand il se pose, et penche un peu en avant.
        float s = Mathf.Sin(p);
        Add(RigRole.Torso, new Vector2(0f, Mathf.Abs(s) * 0.02f * height), -3f + s * 1.5f);
        Add(RigRole.Cape, Vector2.zero, -(8f + Mathf.Abs(s) * 6f));
        Add(RigRole.Weapon, Vector2.zero, s * 4f);
        Add(RigRole.Shield, new Vector2(0f, -Mathf.Abs(s) * 0.01f * height), 0f);
    }

    /// <summary>
    /// Un pied : pendant la première moitié du cycle il se lève et passe devant, pendant la seconde il reste
    /// au sol et glisse vers l'arrière sous le corps qui avance. Les jambes tournent à peine (pas de grand écart).
    /// </summary>
    private void Step(RigRole leg, float phase)
    {
        float lift = Mathf.Max(0f, Mathf.Sin(phase)) * stepHeight * height;
        float forward = -Mathf.Cos(phase) * stepLength * height;
        Add(leg, new Vector2(forward, lift), forward / height * legSwing);
    }

    /// <summary>
    /// Coup circulaire de haut en bas devant le corps : la main monte au-dessus de l'avant du casque (en passant
    /// derrière la tête), décrit un arc devant le corps jusqu'en bas, la lame tournée vers l'extérieur, puis
    /// revient (derrière le corps). Les dégâts tombent au début : armé très court. Renvoie l'opacité de la traînée.
    /// </summary>
    private float AttackByStyle(float u)
    {
        switch (attackStyle)
        {
            case AttackStyle.Bow: return Bow(u);
            case AttackStyle.Throw: return Throw(u);
            case AttackStyle.Thrust: return Thrust(u);
            case AttackStyle.Cast: return Cast(u);
            default: return Attack(u);
        }
    }

    /// <summary>Courbe des gestes brefs : monte vite jusqu'à <paramref name="peak"/>, tient, puis revient en douceur.</summary>
    private static float Burst(float u, float peak, float hold)
    {
        if (u < peak) return EaseOut(u / peak);
        if (u < hold) return 1f;
        return 1f - EaseInOut((u - hold) / Mathf.Max(0.01f, 1f - hold));
    }

    /// <summary>Tir à l'arc : la flèche part au début, l'arc et le corps reculent sous la détente puis se remettent en place.</summary>
    private float Bow(float u)
    {
        float k = Burst(u, 0.12f, 0.2f);
        Add(RigRole.Weapon, new Vector2(-0.04f * height * k, 0.015f * height * k), 10f * k);
        Add(RigRole.Torso, new Vector2(-0.02f * height * k, 0f), 4f * k);
        Add(RigRole.Cape, Vector2.zero, -6f * k);
        Add(RigRole.FrontLeg, Vector2.zero, -3f * k);
        return 0f;
    }

    /// <summary>Lancer par-dessus l'épaule : bras armé en arrière, projeté vers l'avant, puis retour.</summary>
    private float Throw(float u)
    {
        float arm;
        if (u < 0.08f) arm = attackFromCharge ? throwWindup : Mathf.Lerp(0f, throwWindup, EaseOut(u / 0.08f));
        else if (u < 0.22f) arm = Mathf.Lerp(throwWindup, throwSwing, EaseIn((u - 0.08f) / 0.14f));
        else if (u < 0.4f) arm = throwSwing;
        else arm = Mathf.Lerp(throwSwing, 0f, EaseInOut((u - 0.4f) / 0.6f));
        float push = Burst(u, 0.22f, 0.35f);
        Add(RigRole.Weapon, Vector2.zero, arm);
        Add(RigRole.Torso, new Vector2(0.03f * height * push, -0.01f * height * push), -6f * push);
        Add(RigRole.FrontLeg, Vector2.zero, 6f * push);
        Add(RigRole.BackLeg, Vector2.zero, -4f * push);
        Add(RigRole.Cape, Vector2.zero, -8f * push);
        return 0f;
    }

    /// <summary>
    /// Charge sur place (Ogre devant un rempart) : l'arme monte jusqu'à l'armé du lancer et y reste, le corps
    /// se cambre et tremble de plus en plus fort jusqu'au coup.
    /// </summary>
    private void Charge(float t)
    {
        float raise = EaseOut(Mathf.Clamp01(t / 0.35f));
        float shake = Mathf.Sin(t * 55f) * Mathf.Clamp01(t / 2f);
        Add(RigRole.Weapon, Vector2.zero, throwWindup * raise + 2.5f * shake);
        Add(RigRole.Torso, new Vector2((-0.02f * raise + 0.004f * shake) * height, 0f), 5f * raise + 1.5f * shake);
        Add(RigRole.FrontLeg, Vector2.zero, -3f * raise);
        Add(RigRole.BackLeg, Vector2.zero, 3f * raise);
    }

    /// <summary>Piqûre : l'arme part droit devant puis revient ; une lueur jaillit au bout.</summary>
    private float Thrust(float u)
    {
        float k = Burst(u, 0.14f, 0.35f);
        Vector2 reach = new Vector2(thrustReach * height * k, 0.2f * thrustReach * height * k);
        Add(RigRole.Weapon, reach, -12f * k);
        Add(RigRole.SlashEffect, reach, 0f);
        Add(RigRole.Torso, new Vector2(0.03f * height * k, 0f), -5f * k);
        Add(RigRole.FrontLeg, Vector2.zero, 6f * k);
        return u < 0.08f ? u / 0.08f : u < 0.4f ? 1f : Mathf.Clamp01(1f - (u - 0.4f) / 0.3f);
    }

    /// <summary>Sort au bâton : le bâton se lève, une lueur pulse à son sommet, puis il redescend.</summary>
    private float Cast(float u)
    {
        float k = Burst(u, 0.18f, 0.5f);
        Vector2 lift = new Vector2(0.01f * height * k, 0.06f * height * k);
        Add(RigRole.Weapon, lift, 8f * k);
        Add(RigRole.SlashEffect, lift, 0f);
        Add(RigRole.Torso, new Vector2(0f, 0.015f * height * k), 3f * k);
        float pulse = 0.85f + 0.15f * Mathf.Sin(u * 30f);
        return (u < 0.1f ? u / 0.1f : u < 0.55f ? 1f : Mathf.Clamp01(1f - (u - 0.55f) / 0.35f)) * pulse;
    }

    private float Attack(float u)
    {
        Vector2 start = HandOnArc(arcStart, out float startAngle);
        Vector2 offset;
        float angle;
        if (u < 0.12f)
        {
            float k = EaseOut(u / 0.12f);
            offset = start * k;
            angle = startAngle * k;
        }
        else if (u < 0.5f)
        {
            float arc = Mathf.Lerp(arcStart, arcEnd, EaseIn(Mathf.Clamp01((u - 0.12f) / 0.14f)));
            offset = HandOnArc(arc, out angle);
        }
        else
        {
            Vector2 end = HandOnArc(arcEnd, out float endAngle);
            float k = 1f - EaseInOut((u - 0.5f) / 0.5f);
            offset = end * k;
            angle = endAngle * k;
        }
        Add(RigRole.Weapon, offset, angle);
        // À l'armé et au retour, la main traverse le corps : elle passe derrière.
        weaponBehind = u < 0.12f || u > 0.5f;

        float push = u < 0.26f ? EaseOut(u / 0.26f) : 1f - EaseInOut(Mathf.Clamp01((u - 0.3f) / 0.5f));
        Add(RigRole.Torso, new Vector2(lunge * height * push, -0.01f * height * push), -7f * push);
        Add(RigRole.FrontLeg, Vector2.zero, 8f * push);
        Add(RigRole.BackLeg, Vector2.zero, -6f * push);
        Add(RigRole.Cape, Vector2.zero, -10f * push);
        Add(RigRole.Shield, new Vector2(-0.01f * height * push, 0f), 4f * push);

        if (u < 0.13f || u > 0.45f) return 0f;
        return u < 0.22f ? (u - 0.13f) / 0.09f : 1f - (u - 0.22f) / 0.23f;
    }

    /// <summary>Déplacement de la main jusqu'au point de l'arc à cet angle, et rotation qui tourne la lame vers l'extérieur.</summary>
    private Vector2 HandOnArc(float arcAngle, out float rotation)
    {
        float radians = arcAngle * Mathf.Deg2Rad;
        rotation = arcAngle - bladeAngle + 10f;
        return (arcCenter + arcRadius * new Vector2(Mathf.Cos(radians), Mathf.Sin(radians))) * height;
    }

    /// <summary>Vacille, bascule en arrière et rebondit au sol. Renvoie l'angle de chute.</summary>
    private float Death(float t)
    {
        float angle;
        if (t < 0.12f) angle = Mathf.Lerp(0f, 6f, t / 0.12f);
        else if (t < 0.55f) angle = Mathf.Lerp(6f, fallAngle, EaseIn((t - 0.12f) / 0.43f));
        else if (t < 0.72f) angle = fallAngle - Mathf.Sin((t - 0.55f) / 0.17f * Mathf.PI) * 6f;
        else angle = fallAngle;

        float fall = Mathf.Clamp01(angle / fallAngle);
        Add(RigRole.Weapon, Vector2.zero, 35f * fall);
        Add(RigRole.Shield, Vector2.zero, -15f * fall);
        Add(RigRole.FrontLeg, Vector2.zero, 14f * fall);
        Add(RigRole.BackLeg, Vector2.zero, 6f * fall);
        Add(RigRole.Cape, Vector2.zero, 12f * fall);
        return angle;
    }

    /// <summary>Se relève dans un halo doré. Renvoie l'angle de chute restant.</summary>
    private float Revive(float u, out float halo, out Color tint)
    {
        float angle;
        if (u < 0.55f) angle = Mathf.Lerp(fallAngle, 0f, EaseOut(u / 0.55f));
        else if (u < 0.75f) angle = -Mathf.Sin((u - 0.55f) / 0.2f * Mathf.PI) * 4f;
        else angle = 0f;

        halo = u < 0.15f ? u / 0.15f : u > 0.7f ? 1f - (u - 0.7f) / 0.3f : 1f;
        float raise = u > 0.6f ? Mathf.Sin((u - 0.6f) / 0.4f * Mathf.PI) : 0f;
        Add(RigRole.Weapon, Vector2.zero, 15f * raise + 35f * Mathf.Clamp01(angle / fallAngle));
        Add(RigRole.Cape, Vector2.zero, -6f * raise);
        tint = Color.Lerp(Color.Lerp(corpseTint, reviveTint, Mathf.Clamp01(u / 0.3f)), Color.white, Mathf.Clamp01((u - 0.6f) / 0.4f));
        return angle;
    }

    // ------------------------------------------------------------------ application

    private void Add(RigRole role, Vector2 offset, float angle)
    {
        pose.TryGetValue(role, out Pose current);
        current.offset += offset;
        current.angle += angle;
        pose[role] = current;
    }

    private void Apply(float rootAngle, Color tint, float slash, float halo)
    {
        float facing = states.FacingLeft ? -1f : 1f;
        rigRoot.localScale = new Vector3(rootScale.x * facing, rootScale.y, rootScale.z);

        // Bascule autour d'un point du sol : le pied reste en place pendant la chute.
        float angle = rootAngle * facing;
        Vector3 pivot = new Vector3(fallPivot.x * rootScale.x * facing, fallPivot.y * rootScale.y, 0f);
        Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
        rigRoot.localRotation = rotation;
        rigRoot.localPosition = rootPosition + pivot - rotation * pivot;

        foreach (KeyValuePair<RigPart, Rest> entry in rest)
        {
            RigPart part = entry.Key;
            pose.TryGetValue(part.role, out Pose p);
            part.transform.localPosition = entry.Value.position + (Vector3)p.offset;
            part.transform.localRotation = Quaternion.Euler(0f, 0f, entry.Value.angle + p.angle);

            if (part.renderer == null) continue;
            if (part.role == RigRole.Weapon)
            {
                if (weaponOrder == int.MinValue) weaponOrder = part.renderer.sortingOrder;
                part.renderer.sortingOrder = weaponBehind ? weaponBehindOrder : weaponOrder;
            }
            if (part.role == RigRole.SlashEffect) SetColor(part.renderer, Color.white, slash);
            else if (part.role == RigRole.HaloEffect)
            {
                SetColor(part.renderer, Color.white, halo);
                float pulse = 0.9f + 0.15f * Mathf.Sin(Time.time * 10f);
                part.transform.localScale = entry.Value.scale * pulse;
                part.transform.localRotation = Quaternion.Euler(0f, 0f, Time.time * 40f);
            }
            else SetColor(part.renderer, tint, part.renderer.color.a);
        }
    }

    private void SetAlpha(RigRole role, float alpha)
    {
        if (byRole.TryGetValue(role, out RigPart part) && part.renderer != null) SetColor(part.renderer, Color.white, alpha);
    }

    private static void SetColor(SpriteRenderer renderer, Color tint, float alpha)
    {
        tint.a = Mathf.Clamp01(alpha);
        renderer.color = tint;
    }

    private static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x); }
    private static float EaseIn(float x) { x = Mathf.Clamp01(x); return x * x; }
    private static float EaseInOut(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
}
