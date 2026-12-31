using System.Linq;
using UnityEngine;

// Árbol de habilidades. Guerra = level (0-4), Farmeo y Diplomacia (0-3).
public partial class Society
{
    public int farm, dip;
    float nextSkill, nextDefense;
    public static readonly string[] Branches = { "Guerra", "Farmeo", "Diplomacia" };
    static readonly string[] Forms = { "triangular", "circular", "flecha", "doble línea" };
    // oro, piedra, hierro, diamante
    static readonly int[][] Costs = { new[] { 500, 500, 0, 0 }, new[] { 1000, 500, 50, 0 }, new[] { 3000, 0, 500, 100 }, new[] { 5000, 0, 800, 200 } };
    public string FormName => Forms[shape];

    public int Skill(int b) => b == 0 ? level : b == 1 ? farm : dip;
    public static int MaxSkill(int b) => b == 0 ? 4 : 3;
    public string CostText(int b)
    {
        if (Skill(b) >= MaxSkill(b)) return "máximo";
        int[] c = Costs[Skill(b)];
        return $"{c[0]} oro, {c[1]} piedra, {c[2]} hierro, {c[3]} diam.";
    }

    public void SetSkill(int b, int value)
    {
        value = Mathf.Clamp(value, 0, MaxSkill(b));
        if (b == 0) SetArmamentLevel(value);
        else if (b == 1) farm = value;
        else dip = value;
    }

    bool CanBuy(int b)
    {
        if (Skill(b) >= MaxSkill(b)) return false;
        int[] c = Costs[Skill(b)];
        return treasuryGold + FamilyGold >= c[0] && stone >= c[1] && iron >= c[2] && diamond >= c[3];
    }

    void Buy(int b)
    {
        int[] c = Costs[Skill(b)];
        stone -= c[1]; iron -= c[2]; diamond -= c[3];
        float fromState = Mathf.Min(treasuryGold, c[0]);
        treasuryGold -= fromState;
        float rest = c[0] - fromState;
        foreach (Family family in families)
        {
            if (family == null || rest <= 0f) continue;
            float paid = Mathf.Min(family.gold, rest);
            family.gold -= paid;
            rest -= paid;
        }
        SetSkill(b, Skill(b) + 1);
        PlayerTools.Log($"{name} mejoró {Branches[b]} a nivel {Skill(b)}");
    }

    void TreeTick()
    {
        GrowthTick();
        if (farm >= 2)
        {
            float meat = WorldManager.Balance.ranchMeatPerSecond * Time.deltaTime;
            pantry[(int)FoodType.Carne] += meat;
        }
        if (Time.time >= nextSkill)
        {
            nextSkill = Time.time + Mathf.Max(1f, WorldManager.Balance.skillChoiceSeconds);
            var options = new[] { 0, 1, 2 }.Where(CanBuy).ToArray();
            if (!armamentFrozen && options.Length > 0) Buy(options[Random.Range(0, options.Length)]);
        }
        if (dip < 1 || Time.time < nextDefense) return;
        nextDefense = Time.time + 3f;
        SimulationBalance b = WorldManager.Balance;
        foreach (Defense d in Defense.All)
            if (d.owner == this && d.kind < 3)
                d.transform.position = center + (d.transform.position - center).normalized * (radius - (d.kind == 1 ? 4f : 0f));
        int slots = Mathf.FloorToInt(radius * 2f * Mathf.PI / 10f);
        for (int i = 0; i < slots; i++)
            if (TryBuild(i * 360f / slots, radius, dip >= 3 ? 2 : 0, dip >= 3 ? b.strongWallCost : b.wallCost)) return;
        if (dip < 2) return;
        for (int i = 0; i < 4; i++)
            if (TryBuild(45f + i * 90f, radius - 4f, 1, b.cannonCost)) return;
    }

    bool TryBuild(float angle, float distance, int kind, float cost)
    {
        if (treasuryGold < cost) return false;
        Vector3 p = center + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
        Defense old = Defense.All.FirstOrDefault(d => d.owner == this && d.kind < 3 && (d.kind == 1) == (kind == 1) && Vector3.Distance(d.transform.position, p) < 7f);
        if (Mathf.Abs(p.x) > WorldManager.Half || Mathf.Abs(p.z) > WorldManager.Half || Water.Contains(p, 2f)) return false;
        if (old != null && !(kind == 2 && old.kind == 0)) return false;
        if (ProductionStructure.All.Any(s => s != null && Vector3.Distance(s.transform.position, p) < 5f)) return false;
        if (old != null) Object.Destroy(old.gameObject);
        treasuryGold -= cost;
        Defense.Create(this, kind, p);
        return true;
    }

    public Vector3 DefensePost(Unit unit)
    {
        Defense wall = Defense.All.Where(d => d.owner == this && (d.kind == 0 || d.kind == 2))
            .OrderBy(d => (d.transform.position - unit.transform.position).sqrMagnitude).FirstOrDefault();
        return wall ? Vector3.MoveTowards(wall.transform.position, center, 2f) : RandomSettlementCenter();
    }

    public bool UsingForm => strategy == Strategy.Formacion && enemies.Count > 0;

    public float RangedBoost(bool shoot) => !shoot || !UsingForm ? 1f : shape == 0 ? 1.25f : shape == 2 ? 1.3f : 1f;

    public float SpeedFactor(Role role)
    {
        if (role == Role.Guerrero) return UsingForm && shape == 1 ? 1.1f : 1f;
        return farm >= 3 && (role == Role.Granjero || role == Role.Minero) ? 1.3f : 1f;
    }

    Vector3 FormationPoint(Unit unit, System.Collections.Generic.List<Unit> army, Society enemy)
    {
        Vector3 local;
        if (shape == 3) // escudos y espadas delante, arqueros detrás
        {
            var row = army.Where(m => m.IsArcher == unit.IsArcher).ToList();
            local = new Vector3((row.IndexOf(unit) - (row.Count - 1) / 2f) * 1.8f, 0f, unit.IsArcher ? -4f : 3f);
        }
        else
        {
            Vector2[] points = shape == 0 ? new[] { new Vector2(0, 10), new Vector2(10, -7), new Vector2(-10, -7) }
                : shape == 2 ? new[] { new Vector2(0, 12), new Vector2(8, 3), new Vector2(3, 3), new Vector2(3, -10),
                    new Vector2(-3, -10), new Vector2(-3, 3), new Vector2(-8, 3) }
                : Enumerable.Range(0, 16).Select(i => new Vector2(Mathf.Sin(i * Mathf.PI / 8f), Mathf.Cos(i * Mathf.PI / 8f)) * 10f).ToArray();
            float t = Mathf.Max(0, army.IndexOf(unit)) / (float)army.Count * points.Length;
            int k = (int)t % points.Length;
            Vector2 v = Vector2.Lerp(points[k], points[(k + 1) % points.Length], t - (int)t);
            local = new Vector3(v.x, 0f, v.y);
        }
        return anchor + Quaternion.LookRotation(enemy.center - center) * local;
    }
}

public partial class Unit
{
    public bool IsArcher => bow;
    public bool IsMounted => mounted;
    public bool IsArmored => armored;

    // Multiplicador del daño recibido: escudo, armadura, formación y muros (solo un muro cuenta).
    float DamageTaken()
    {
        SimulationBalance b = WorldManager.Balance;
        float factor = shield ? 1f - (b.shieldReduction + b.shieldPerTier * weaponTier) : 1f;
        if (role != Role.Guerrero || society == null) return factor;
        if (armored) factor *= 1f - (b.armorReduction + b.armorPerTier * weaponTier);
        float life = 1f + Defense.WallBonus(this);
        if (society.UsingForm && society.FormName == "triangular" && !bow) life += .1f;
        if (society.UsingForm && society.FormName == "circular") life += .15f;
        return factor / life;
    }
}