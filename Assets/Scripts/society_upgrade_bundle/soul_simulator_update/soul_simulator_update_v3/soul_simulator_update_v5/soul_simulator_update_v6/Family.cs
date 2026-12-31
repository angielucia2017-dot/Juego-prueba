using System.Collections.Generic;
using System.Linq;

// Una familia nace cuando dos habitantes forman una pareja y tienen descendencia.
// Cada habitante inicial comienza en una familia individual; al formar una pareja,
// ambas familias se unen y sus hijos comparten el mismo fondo familiar.
public class Family
{
    static int nextId;

    public readonly int id;
    public string Name => "Familia " + id;
    public readonly List<Unit> members = new List<Unit>();
    public float gold;
    public float lifetimeGold;
    public ProductionStructure home { get; private set; }
    public int Children => members.Count(member => member != null && member.HasParents);

    Family()
    {
        id = ++nextId;
    }

    public static Family CreateSingle(Society society, Unit member)
    {
        Family family = new Family();
        family.AddMember(member);
        if (society != null) society.RegisterFamily(family);
        return family;
    }

    public static Family FormPair(Society society, Unit parentA, Unit parentB)
    {
        if (parentA == null) return null;
        if (parentB == null || parentA == parentB)
            return parentA.family != null ? parentA.family : CreateSingle(society, parentA);

        Family first = parentA.family ?? CreateSingle(society, parentA);
        Family second = parentB.family ?? CreateSingle(society, parentB);
        if (first != second)
        {
            foreach (Unit member in second.members.ToList()) first.AddMember(member);
            first.gold += second.gold;
            first.lifetimeGold += second.lifetimeGold;
            if (first.home == null && second.home != null)
            {
                first.home = second.home;
                second.home.SetResidentFamily(first);
                second.home = null;
            }
            else if (second.home != null)
            {
                second.home.ReleaseFamily();
                second.home = null;
            }
            second.members.Clear();
            if (society != null) society.UnregisterFamily(second);
        }

        parentA.SetPartner(parentB);
        parentB.SetPartner(parentA);
        if (society != null) society.RegisterFamily(first);
        return first;
    }

    public void AddMember(Unit member)
    {
        if (member == null || members.Contains(member)) return;
        if (member.family != null && member.family != this) member.family.RemoveMember(member);
        members.Add(member);
        member.SetFamily(this);
    }

    public void RemoveMember(Unit member)
    {
        if (member == null) return;
        members.Remove(member);
        if (member.family == this) member.SetFamily(null);
        Unit partner = member.Partner;
        if (partner != null && partner.Partner == member) partner.SetPartner(null);
        if (partner != null) member.SetPartner(null);
        if (members.Count == 0 && home != null)
        {
            home.ReleaseFamily();
            home = null;
        }
    }

    internal void SetHome(ProductionStructure value) => home = value;

    public void AddGold(float amount)
    {
        if (amount <= 0f) return;
        gold += amount;
        lifetimeGold += amount;
    }
}

public partial class Unit
{
    public Family family { get; private set; }
    public Unit ParentA { get; private set; }
    public Unit ParentB { get; private set; }
    public Unit Partner { get; private set; }
    public bool HasParents { get; private set; }

    internal void SetFamily(Family value) => family = value;
    internal void SetPartner(Unit value) => Partner = value;
    internal void SetParents(Unit parentA, Unit parentB)
    {
        ParentA = parentA;
        ParentB = parentB;
        HasParents = true;
    }
}
