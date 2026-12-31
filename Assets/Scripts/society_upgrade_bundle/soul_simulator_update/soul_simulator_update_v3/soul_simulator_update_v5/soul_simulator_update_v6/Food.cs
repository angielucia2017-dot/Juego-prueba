using System.Linq;
using UnityEngine;

public enum FoodType { Fruta, Carne, Pez, Pan }

public static class Water
{
    public const float Radius = 22f;
    public static readonly Vector3[] Lakes = { new Vector3(150, 0, 0), new Vector3(-150, 0, 0), new Vector3(0, 0, 120), new Vector3(0, 0, -120) };
    public static bool Contains(Vector3 p, float margin) => Lakes.Any(l => Vector3.Distance(l, p) < Radius + margin);

    public static void Spawn()
    {
        foreach (Vector3 lake in Lakes)
        {
            var root = new GameObject("Lago").transform;
            root.position = lake;
            WorldManager.Part(root, PrimitiveType.Cylinder, new Vector3(0f, .05f, 0f), new Vector3(Radius * 2f, .05f, Radius * 2f), new Color(.15f, .45f, .8f));
        }
    }
}

public partial class Society
{
    static readonly float[] Yields = { 10f, 20f, 35f, 40f };
    public float[] pantry => citizenFoodStock; // un solo almacén: el comedor
    public int conquests;
    float growthBonus, nextGrowth;

    // Producción = toda la comida guardada en el comedor.
    public float food
    {
        get => pantry.Sum();
        set
        {
            float difference = value - pantry.Sum();
            if (difference >= 0f) { pantry[0] += difference; return; }
            for (int i = 0; i < pantry.Length; i++)
            {
                float taken = Mathf.Min(pantry[i], -difference);
                pantry[i] -= taken;
                difference += taken;
            }
        }
    }

    public float TotalGold => treasuryGold + FamilyGold;
    public bool HasMill => Defense.All.Any(d => d.owner == this && d.kind == 3);

    public void Produce(Unit producer, FoodType type, float bonus = 0f)
    {
        float amount = WorldManager.Balance.fishYield * WorldManager.Balance.LevelMultiplier(farm) + bonus;
        producer.CarryFoodToComedor(type, CreditProduction(producer, amount));
        producer.RecordHumanHarvest(amount);
    }

    void GrowthTick()
    {
        if (Time.time < nextGrowth) return;
        nextGrowth = Time.time + 5f;
        SimulationBalance b = WorldManager.Balance;
        float globalGold = WorldManager.Societies.Sum(s => s.TotalGold);
        float share = globalGold > 0f ? TotalGold / globalGold : 0f;
        float target = conquests * b.radiusPerConquest + share * b.radiusByGoldShare + (level + farm + dip) * b.radiusPerSkill;
        Grow(target - growthBonus);
        growthBonus = target;

        if (farm >= 1 && !HasMill && Placement.TryFindSpot(this, StructureKind.Casa, out Vector3 spot))
            Defense.Create(this, 3, spot);
        if (farm < 3 || Defense.All.Any(d => d.owner == this && d.kind == 4)) return;
        foreach (Vector3 lake in Water.Lakes)
        {
            Vector3 shore = lake + (center - lake).normalized * Water.Radius;
            if (Vector3.Distance(center, shore) > radius) continue;
            Defense.Create(this, 4, shore);
            return;
        }
    }
}

public partial class Unit
{
    bool atPort;

    bool FishAtPort()
    {
        Defense port = society.members.IndexOf(this) % 3 == 0
            ? Defense.All.FirstOrDefault(d => d.owner == society && d.kind == 4) : null;
        atPort = port;
        if (!atPort) return false;
        node = null;
        productionSite = null;
        if (!MoveTo(port.transform.position, 2f, 4.5f)) return true;
        work += Time.deltaTime;
        if (work < CollectionDuration(false)) return true;
        work = 0f;
        society.Produce(this, FoodType.Pez, WorldManager.Balance.portFishBonus);
        return true;
    }
}