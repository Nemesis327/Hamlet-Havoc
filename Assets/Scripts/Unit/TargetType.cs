/// <summary>Cible préférée d'une unité. Les valeurs sont sérialisées : ajouter à la fin uniquement.</summary>
public enum TargetType
{
    Unit,       // Unités ennemies uniquement
    Building,   // Bâtiments uniquement
    Both,       // Le plus proche, unité ou bâtiment
    Defense     // Bâtiments défensifs en priorité, puis les autres bâtiments
}
