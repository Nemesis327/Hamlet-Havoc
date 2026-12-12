/// <summary>
/// Une ligne de la fiche affichée au survol d'un bâtiment ou d'une unité :
/// une caractéristique (pictogramme + valeur) ou un passif (pictogramme + texte court + valeur).
/// </summary>
public readonly struct InfoLine
{
    public readonly InfoIcon Icon;
    /// <summary>Texte court du passif (vide pour une caractéristique).</summary>
    public readonly string Text;
    /// <summary>Valeur mise en avant (vide si le passif n'en a pas).</summary>
    public readonly string Value;

    public InfoLine(InfoIcon icon, string text, string value)
    {
        Icon = icon;
        Text = text ?? string.Empty;
        Value = value ?? string.Empty;
    }

    /// <summary>Caractéristique : pictogramme et valeur seulement.</summary>
    public static InfoLine Stat(InfoIcon icon, string value) => new InfoLine(icon, string.Empty, value);

    /// <summary>Caractéristique entière.</summary>
    public static InfoLine Stat(InfoIcon icon, int value) => Stat(icon, value.ToString());

    /// <summary>Caractéristique décimale (une décimale au plus).</summary>
    public static InfoLine Stat(InfoIcon icon, float value) => Stat(icon, Number(value));

    /// <summary>Passif : pictogramme, texte court et valeur facultative.</summary>
    public static InfoLine Passive(InfoIcon icon, string text, string value = "") => new InfoLine(icon, text, value);

    /// <summary>Nombre affiché avec une décimale au plus (virgule française).</summary>
    public static string Number(float value) =>
        value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

    /// <summary>Durée en secondes (« 2 s »).</summary>
    public static string Seconds(float value) =>
        value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " s";

    /// <summary>Pourcentage d'un multiplicateur ou d'une fraction (1.15 → « +15 % », 0.7 → « 70 % »).</summary>
    public static string Percent(float fraction, bool signed = false)
    {
        int percent = UnityEngine.Mathf.RoundToInt(fraction * 100f);
        return (signed && percent > 0 ? "+" : string.Empty) + percent + " %";
    }
}
