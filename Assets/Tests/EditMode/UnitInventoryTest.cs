using NUnit.Framework;

public class UnitInventoryTest
{
    UnitInventory inv = new UnitInventory();

    [Test]
    public void TestAddUnit()
    {
        Assert.AreEqual(inv.getNumberOfUnitsInInventory(), 0);
        Assert.IsEmpty(inv.getUnits());

        UnitObject unit = new Paladin();
        inv.AddUnitInInventory(unit);
        Assert.AreEqual(inv.getNumberOfUnitsInInventory(), 1);
        Assert.IsNotEmpty(inv.getUnits());

        inv.EmptyUnits();
    }
    [Test]
    public void TestRemoveUnit()
    {
        UnitObject unit = new Paladin();
        unit.SetName("Test");
        inv.AddUnitInInventory(unit);
        Assert.AreEqual(inv.getNumberOfUnitsInInventory(), 1);
        Assert.IsNotEmpty(inv.getUnits());

        UnitObject otherUnit = new TestUnit();
        inv.RemoveUnitFromInventory(otherUnit);
        Assert.AreEqual(inv.getNumberOfUnitsInInventory(), 1);
        Assert.IsNotEmpty(inv.getUnits());

        inv.RemoveUnitFromInventory(unit);
        Assert.AreEqual(inv.getNumberOfUnitsInInventory(), 0);
        Assert.IsEmpty(inv.getUnits());

        inv.RemoveUnitFromInventory(unit);
        Assert.AreEqual(inv.getNumberOfUnitsInInventory(), 0);
        Assert.IsEmpty(inv.getUnits());

        inv.EmptyUnits();
    }
    [Test]
    public void TestIsUnitInInventory()
    {
        UnitObject unit = new Paladin();
        unit.SetName("Test");
        inv.AddUnitInInventory(unit);
        Assert.AreEqual(inv.getNumberOfUnitsInInventory(), 1);
        Assert.IsNotEmpty(inv.getUnits());

        Assert.IsTrue(inv.isUnitInInventory(unit));

        UnitObject otherUnit = new TestUnit();
        Assert.AreEqual(inv.getNumberOfUnitsInInventory(), 1);
        Assert.IsNotEmpty(inv.getUnits());

        Assert.IsFalse(inv.isUnitInInventory(otherUnit));

        inv.EmptyUnits();
    }
}
