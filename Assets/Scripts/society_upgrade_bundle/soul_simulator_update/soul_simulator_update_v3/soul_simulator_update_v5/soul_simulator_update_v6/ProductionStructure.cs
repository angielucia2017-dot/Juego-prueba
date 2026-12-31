using System.Collections.Generic;
using UnityEngine;

public enum StructureKind { Casa, Parcela, Corral, PuestoPesca }

// Casas y edificios productivos. Los cultivos, corrales y puestos guardan comida;
// únicamente un granjero puede trabajar el lugar y trasladarla al almacén del reino.
public class ProductionStructure : MonoBehaviour
{
    public static readonly List<ProductionStructure> All = new List<ProductionStructure>();

    public Society owner;
    public StructureKind kind;
    public float storedFood;
    public int animals;
    public float area = 4f;
    [Range(1, 4)] public int HouseLevel = 1;
    public Family residentFamily { get; private set; }
    public bool IsAvailableForPurchase { get; private set; }
    public int FamilyPurchasePrice => FamilyPriceForLevel(HouseLevel);

    float productionClock;
    float nextExpansion;
    Transform visuals;
    ResourceNode fishingSource;

    public int ResidentCapacity => kind == StructureKind.Casa ? HouseCapacity(HouseLevel) : 0;
    public bool HasFoodToCollect => storedFood >= .5f;

    public static int HouseCapacity(int level)
    {
        switch (Mathf.Clamp(level, 1, 4))
        {
            case 1: return 4;
            case 2: return 10;
            case 3: return 20;
            default: return 40;
        }
    }

    // Compatibilidad con llamadas antiguas: los costes actuales usan el mercado de oro.
    public static int HouseUpgradeCost(int currentLevel) => StateUpgradeCost(currentLevel);
    public static int HouseBuildCost(int level) => StateBuildCost(level);

    // Economía de vivienda: el estado paga 50/100/150/200 y la familia
    // compra la residencia por 100/150/200/250 según el nivel.
    public static int StateBuildCost(int level)
    {
        int clampedLevel = Mathf.Clamp(level, 1, 4);
        float baseCost = Mathf.Max(50f, WorldManager.Balance.stateHouseBuildBaseGold);
        float step = Mathf.Max(50f, WorldManager.Balance.housePriceStepGold);
        return Mathf.RoundToInt(baseCost + (clampedLevel - 1) * step);
    }

    public static int StateUpgradeCost(int currentLevel) => StateBuildCost(Mathf.Clamp(currentLevel + 1, 2, 4));

    public static int FamilyPriceForLevel(int level)
    {
        int clampedLevel = Mathf.Clamp(level, 1, 4);
        float basePrice = Mathf.Max(100f, WorldManager.Balance.familyHousePurchaseBaseGold);
        float step = Mathf.Max(50f, WorldManager.Balance.housePriceStepGold);
        return Mathf.RoundToInt(basePrice + (clampedLevel - 1) * step);
    }

    float HouseHealth => HouseLevel == 1 ? 180f : HouseLevel == 2 ? 420f : HouseLevel == 3 ? 900f : 1800f;

    public static ProductionStructure Create(Society society, StructureKind structureKind, Vector3 position)
    {
        GameObject root = new GameObject(structureKind.ToString());
        root.transform.position = structureKind == StructureKind.PuestoPesca ? position
            : Placement.Resolve(society, Placement.Size(structureKind), position);
        ProductionStructure structure = root.AddComponent<ProductionStructure>();
        structure.Initialize(society, structureKind);
        return structure;
    }

    public static ProductionStructure CreateFishingPost(Society society, ResourceNode source)
    {
        if (source == null || source.FishingPost != null) return source != null ? source.FishingPost : null;
        ProductionStructure post = Create(society, StructureKind.PuestoPesca, source.transform.position);
        post.fishingSource = source;
        source.FishingPost = post;
        return post;
    }

    void Initialize(Society society, StructureKind structureKind)
    {
        owner = society;
        kind = structureKind;
        IsAvailableForPurchase = kind == StructureKind.Casa;
        visuals = new GameObject("Visuales").transform;
        visuals.SetParent(transform, false);
        All.Add(this);
        if (owner != null) owner.RegisterStructure(gameObject, kind == StructureKind.Casa);
        BuildVisuals();
        StructureHealth health = gameObject.AddComponent<StructureHealth>();
        health.Initialize(owner, StructureMaxHealth());
    }

    float StructureMaxHealth()
    {
        if (kind == StructureKind.Casa) return HouseHealth;
        if (kind == StructureKind.Corral) return 240f;
        if (kind == StructureKind.Parcela) return 160f;
        return 200f;
    }

    void ClearVisuals()
    {
        if (visuals == null) return;
        for (int i = visuals.childCount - 1; i >= 0; i--)
            Destroy(visuals.GetChild(i).gameObject);
    }

    void BuildVisuals()
    {
        if (kind == StructureKind.Casa)
        {
            float width = HouseLevel == 1 ? 3f : HouseLevel == 2 ? 4.5f : HouseLevel == 3 ? 6.5f : 9f;
            float height = HouseLevel == 1 ? 2.2f : HouseLevel == 2 ? 3f : HouseLevel == 3 ? 4f : 5.5f;
            Color wall = HouseLevel == 1 ? new Color(.78f, .62f, .42f) :
                HouseLevel == 2 ? new Color(.72f, .59f, .43f) :
                HouseLevel == 3 ? new Color(.62f, .59f, .52f) : new Color(.75f, .72f, .64f);

            GameObject walls = WorldManager.Part(visuals, PrimitiveType.Cube,
                new Vector3(0f, height * .5f, 0f), new Vector3(width, height, width), wall);
            walls.name = "Muros";
            GameObject roof = WorldManager.Part(visuals, PrimitiveType.Cube,
                new Vector3(0f, height + width * .22f, 0f), new Vector3(width * 1.12f, width * .45f, width * 1.12f),
                owner != null ? owner.color : Color.gray);
            roof.name = "Techo";
            roof.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            GameObject door = WorldManager.Part(visuals, PrimitiveType.Cube,
                new Vector3(0f, .75f, -width * .5f - .015f), new Vector3(.55f, 1.5f, .12f), new Color(.3f, .17f, .08f));
            door.name = "Puerta";
        }
        else if (kind == StructureKind.Parcela)
        {
            area = Mathf.Max(4f, area);
            CreatePlotVisual(Mathf.Sqrt(area), Mathf.Sqrt(area));
            nextExpansion = Time.time + 45f;
        }
        else if (kind == StructureKind.Corral)
        {
            // Recinto rectangular amplio con suelo contrastado, postes y dos travesaños.
            // Todo usa cubos para que se lea como una construcción low-poly desde lejos.
            Color wood = new Color(.38f, .22f, .1f);
            float half = 5.2f;
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .035f, 0f),
                new Vector3(half * 2f, .07f, half * 2f), new Color(.36f, .29f, .17f));

            foreach (float railY in new[] { .36f, .92f })
            {
                WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(-half, railY, 0f), new Vector3(.16f, .16f, half * 2f), wood);
                WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(half, railY, 0f), new Vector3(.16f, .16f, half * 2f), wood);
                WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, railY, -half), new Vector3(half * 2f, .16f, .16f), wood);
                WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, railY, half), new Vector3(half * 2f, .16f, .16f), wood);
            }

            for (int i = -1; i <= 1; i++)
            {
                WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(i * 3.4f, .65f, -half), new Vector3(.24f, 1.3f, .24f), new Color(.58f, .35f, .15f));
                WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(i * 3.4f, .65f, half), new Vector3(.24f, 1.3f, .24f), new Color(.58f, .35f, .15f));
                WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(-half, .65f, i * 3.4f), new Vector3(.24f, 1.3f, .24f), new Color(.58f, .35f, .15f));
                WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(half, .65f, i * 3.4f), new Vector3(.24f, 1.3f, .24f), new Color(.58f, .35f, .15f));
            }

            // Entrada y cobertizo de alimento del ganado.
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .52f, -half), new Vector3(1.7f, .9f, .2f), new Color(.58f, .36f, .17f));
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(2.9f, 1.15f, 2.9f), new Vector3(2.2f, .18f, 1.8f), new Color(.52f, .3f, .13f));
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(2.9f, 1.65f, 2.9f), new Vector3(2.5f, .18f, 2.1f), new Color(.63f, .4f, .18f));
        }
        else if (kind == StructureKind.PuestoPesca)
        {
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .025f, 0f),
                new Vector3(5.5f, .05f, 5.5f), new Color(.12f, .42f, .78f));
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .22f, 0f),
                new Vector3(1.2f, .25f, 5f), new Color(.48f, .3f, .16f));
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .22f, 0f),
                new Vector3(5f, .25f, 1.2f), new Color(.48f, .3f, .16f));
        }
    }

    void CreatePlotVisual(float width, float depth)
    {
        GameObject soil = WorldManager.Part(visuals, PrimitiveType.Cube,
            new Vector3(0f, .08f, 0f), new Vector3(width, .14f, depth), new Color(.34f, .19f, .09f));
        soil.name = "Tierra de cultivo";
        int rows = Mathf.Clamp(Mathf.RoundToInt(depth / .8f), 2, 8);
        for (int i = 0; i < rows; i++)
        {
            float z = -depth * .4f + i * (depth * .8f / Mathf.Max(1, rows - 1));
            WorldManager.Part(visuals, PrimitiveType.Cube,
                new Vector3(0f, .18f, z), new Vector3(width * .8f, .035f, .07f), new Color(.23f, .13f, .07f));
        }
    }

    public bool UpgradeHouse()
    {
        if (kind != StructureKind.Casa || HouseLevel >= 4) return false;
        HouseLevel++;
        ClearVisuals();
        BuildVisuals();
        StructureHealth health = GetComponent<StructureHealth>();
        if (health != null) health.ResetHealth(HouseHealth);
        return true;
    }

    public void SetAvailableForPurchase(bool value)
    {
        if (kind == StructureKind.Casa && residentFamily == null) IsAvailableForPurchase = value;
    }

    public bool SellToFamily(Family family)
    {
        if (kind != StructureKind.Casa || family == null || !IsAvailableForPurchase
            || residentFamily != null || family.home != null || family.gold < FamilyPurchasePrice)
            return false;

        int price = FamilyPurchasePrice;
        family.gold -= price;
        if (owner != null) owner.treasuryGold += price;
        SetResidentFamily(family);
        PlayerTools.Log(family.Name + " compró una vivienda nivel " + HouseLevel + " por " + price + " de oro");
        return true;
    }

    internal void SetResidentFamily(Family family)
    {
        if (residentFamily != null && residentFamily != family) residentFamily.SetHome(null);
        residentFamily = family;
        IsAvailableForPurchase = false;
        if (family != null) family.SetHome(this);
    }

    public void ReleaseFamily()
    {
        if (residentFamily != null) residentFamily.SetHome(null);
        residentFamily = null;
        IsAvailableForPurchase = true;
    }

    void Update()
    {
        if (owner == null) return;

        if (kind == StructureKind.Parcela && owner.ProductionLevel >= 1)
        {
            // +1 de comida cada 5 segundos por m².
            storedFood += area * Time.deltaTime / 5f;
            if (Time.time >= nextExpansion && area < 64f)
            {
                ExpandPlot();
                nextExpansion = Time.time + 60f;
            }
        }
        else if (kind == StructureKind.Corral && owner.ProductionLevel >= 2 && animals > 0)
        {
            productionClock += Time.deltaTime;
            while (productionClock >= 12f)
            {
                productionClock -= 12f;
                storedFood += 3f;
            }
        }
        else if (kind == StructureKind.PuestoPesca && owner.ProductionLevel >= 3)
        {
            productionClock += Time.deltaTime;
            while (productionClock >= 3f)
            {
                productionClock -= 3f;
                storedFood += 1f;
            }
        }
    }

    void ExpandPlot()
    {
        float side = Mathf.Sqrt(area) + 1f;
        area = side * side;
        ClearVisuals();
        CreatePlotVisual(side, side);
        PlayerTools.Log(owner.name + " amplió una parcela agrícola");
    }

    public void AddAnimal(Kind animalKind)
    {
        if (kind != StructureKind.Corral) return;
        animals++;
        Color coat = animalKind == Kind.Vaca ? new Color(.88f, .86f, .78f) : new Color(.92f, .48f, .55f);
        GameObject animalRoot = new GameObject(animalKind + " en corral");
        animalRoot.transform.SetParent(visuals, false);
        animalRoot.transform.localPosition = new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
        CorralAnimal wander = animalRoot.AddComponent<CorralAnimal>();
        wander.halfBounds = new Vector2(4.2f, 4.2f);

        if (animalKind == Kind.Vaca)
        {
            WorldManager.Part(animalRoot.transform, PrimitiveType.Cube, new Vector3(0f, .65f, 0f), new Vector3(.95f, .75f, 1.35f), coat);
            WorldManager.Part(animalRoot.transform, PrimitiveType.Cube, new Vector3(0f, 1.18f, .48f), new Vector3(.55f, .55f, .55f), coat);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -.28f : .28f;
                float z = i < 2 ? -.42f : .42f;
                WorldManager.Part(animalRoot.transform, PrimitiveType.Cube, new Vector3(x, .2f, z), new Vector3(.12f, .4f, .12f), coat);
            }
        }
        else
        {
            WorldManager.Part(animalRoot.transform, PrimitiveType.Cube, new Vector3(0f, .55f, 0f), new Vector3(.85f, .6f, 1.05f), coat);
            WorldManager.Part(animalRoot.transform, PrimitiveType.Cube, new Vector3(0f, .9f, .4f), new Vector3(.5f, .45f, .45f), coat);
            WorldManager.Part(animalRoot.transform, PrimitiveType.Cube, new Vector3(0f, .75f, .7f), new Vector3(.28f, .16f, .12f), new Color(.72f, .28f, .36f));
        }
    }

    public float CollectFood()
    {
        float result = storedFood > 0f && owner != null ? WorldManager.Balance.Yield(kind, owner.farm) : 0f;
        storedFood = 0f;
        return result;
    }

    public void TransferOwner(Society newOwner)
    {
        if (newOwner == null || newOwner == owner) return;
        if (owner != null) owner.UnregisterStructure(gameObject, kind == StructureKind.Casa);
        owner = newOwner;
        owner.RegisterStructure(gameObject, kind == StructureKind.Casa);

        Transform roof = visuals != null ? visuals.Find("Techo") : null;
        if (roof != null)
        {
            Renderer renderer = roof.GetComponent<Renderer>();
            if (renderer != null) renderer.material.color = owner.color;
        }
        StructureHealth health = GetComponent<StructureHealth>();
        if (health != null) health.TransferOwner(owner);
    }

    public void DestroyByEnemy()
    {
        if (residentFamily != null) ReleaseFamily();
        if (owner != null) owner.UnregisterStructure(gameObject, kind == StructureKind.Casa);
        if (fishingSource != null && fishingSource.FishingPost == this) fishingSource.FishingPost = null;
        All.Remove(this);
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (residentFamily != null) ReleaseFamily();
        All.Remove(this);
        if (owner != null) owner.UnregisterStructure(gameObject, kind == StructureKind.Casa);
        if (fishingSource != null && fishingSource.FishingPost == this) fishingSource.FishingPost = null;
    }
}