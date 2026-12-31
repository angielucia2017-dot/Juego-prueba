using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Pon SOLO este script en un GameObject vacío: crea el mundo y sus sistemas.
public class WorldManager : MonoBehaviour
{
    public static readonly List<Society> Societies = new List<Society>();
    public const float Half = 200f;

    [Header("Balance de la simulación")]
    public SimulationBalance balance = new SimulationBalance();
    public static WorldManager Instance { get; private set; }
    public static SimulationBalance Balance => Instance != null && Instance.balance != null ? Instance.balance : fallbackBalance;
    static SimulationBalance fallbackBalance = new SimulationBalance();

    static Material baseMat;
    float nextFormation;
    float nextTreeAssignment;
    int created;

    void Awake()
    {
        Instance = this;
        if (balance == null) balance = new SimulationBalance();
    }

    void Start()
    {
        // Limpia objetos creados por ejecuciones previas de Start (incluido DayNight
        // si Unity ejecutó su Start antes que el de este administrador).
        foreach (Unit unit in Unit.All.ToList()) if (unit != null) Destroy(unit.gameObject);
        foreach (ResourceNode resource in ResourceNode.All.ToList()) if (resource != null) Destroy(resource.gameObject);
        foreach (ProductionStructure structure in ProductionStructure.All.ToList()) if (structure != null) Destroy(structure.gameObject);
        Unit.All.Clear();
        ResourceNode.All.Clear();
        ProductionStructure.All.Clear();
        foreach (CivicBuilding building in CivicBuilding.All.ToList())
            if (building != null) Destroy(building.gameObject);
        CivicBuilding.All.Clear();
        Societies.Clear();


        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Terreno low-poly";
        ground.transform.position = new Vector3(0f, -.18f, 0f);
        ground.transform.localScale = new Vector3(Half * 2f, .36f, Half * 2f);
        ground.GetComponent<Renderer>().material.color = new Color(.35f, .55f, .25f);

        if (FindObjectsOfType<Light>().Length == 0)
        {
            Light light = new GameObject("Sol").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);
        }

        Camera camera = Camera.main;
        if (camera == null)
        {
            camera = new GameObject("Camara").AddComponent<Camera>();
            camera.tag = "MainCamera";
        }

        if (!camera.GetComponent<RTSCamera>()) camera.gameObject.AddComponent<RTSCamera>();
        if (!GetComponent<PlayerTools>()) gameObject.AddComponent<PlayerTools>();
        if (!GetComponent<HumanitySystem>()) gameObject.AddComponent<HumanitySystem>();

        DayNight dayNight = FindObjectOfType<DayNight>();
        if (dayNight == null) dayNight = gameObject.AddComponent<DayNight>();
        dayNight.PopulateWorld(true);
        NaturalCave.Generate(Balance.naturalCaveCount, Half);
        Water.Spawn();
        if (!GetComponent<DiplomacySystem>()) gameObject.AddComponent<DiplomacySystem>();
        if (!GetComponent<DiplomacyHUD>()) gameObject.AddComponent<DiplomacyHUD>();
        foreach (float x in new[] { -70f, 70f })
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 offset = Random.insideUnitCircle * 5f;
                Unit.Create(new Vector3(x + offset.x, 0f, offset.y));
            }
        }
    }

    public static GameObject Part(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Collider collider = part.GetComponent<Collider>();
        if (collider) Destroy(collider);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().material.color = color;
        return part;
    }

    public static LineRenderer Line(Color color, float width)
    {
        if (baseMat == null) baseMat = new Material(Shader.Find("Sprites/Default"));
        GameObject lineObject = new GameObject("Linea");
        LineRenderer line = lineObject.AddComponent<LineRenderer>();
        line.material = baseMat;
        line.startColor = line.endColor = color;
        line.widthMultiplier = width;
        return line;
    }

    void Update()
    {
        if (Time.time >= nextFormation)
        {
            nextFormation = Time.time + 1f;
            FormSocieties();
        }

        if (Time.time >= nextTreeAssignment)
        {
            nextTreeAssignment = Time.time + 5f;
            AssignUnclaimedTrees();
        }

        foreach (Society society in Societies.ToList()) society.Tick();

        // Derrota: una civilización en guerra sin guerreros pierde la batalla.
        foreach (Society society in Societies.ToList())
        {
            if (!Societies.Contains(society) || society.Warriors > 0) continue;
            Society winner = society.enemies.Keys.FirstOrDefault(enemy => enemy != null && enemy.Warriors > 0);
            if (winner != null) society.Defeat(winner);
            else foreach (Society enemy in society.enemies.Keys.ToList()) society.MakePeace(enemy);
        }

        // Cacería del rey: si muere, el vencedor absorbe el reino.
        foreach (Society society in Societies.ToList())
        {
            Society loser = society.hunt;
            if (loser == null || !Societies.Contains(society)) continue;
            if (!Societies.Contains(loser) || society.Warriors == 0)
            {
                society.hunt = null;
                society.prey = null;
            }
            else if (society.prey == null)
            {
                society.hunt = null;
                Conquer(loser, society);
            }
        }

        foreach (Society society in Societies.Where(item => item.members.Count == 0).ToList()) Dissolve(society, true);
    }

    void FormSocieties()
    {
        foreach (Unit unit in Unit.All.ToList())
        {
            if (unit == null || unit.society != null) continue;

            Society home = Societies.FirstOrDefault(society => society.ContainsPosition(unit.transform.position));
            if (home != null)
            {
                home.Add(unit);
                continue;
            }

            List<Unit> group = Unit.All.Where(other => other != null && other.society == null
                && Vector3.Distance(other.transform.position, unit.transform.position) < 8f).ToList();
            if (group.Count < 3) continue;

            Vector3 center = Vector3.zero;
            foreach (Unit member in group) center += member.transform.position;
            Society newSociety = new Society(++created, center / group.Count);
            Societies.Add(newSociety);
            newSociety.InitializeHumanity();
            foreach (Unit member in group) newSociety.Add(member);

            // Casas iniciales repartidas al azar, sin solaparse.
            for (int i = 0; i < Balance.startingHouses; i++)
                if (Placement.TryFindSpot(newSociety, StructureKind.Casa, out Vector3 spot))
                    ProductionStructure.Create(newSociety, StructureKind.Casa, spot);

            // Cada reino comienza con acceso cercano a zonas de pesca para cuando desbloquee pesquería.
            for (int i = 0; i < 2; i++)
            {
                Vector2 fishingOffset = Random.insideUnitCircle.normalized * Random.Range(18f, 32f);
                ResourceNode.Create(newSociety.center + new Vector3(fishingOffset.x, 0f, fishingOffset.y), Kind.Pez);
            }

            for (int i = 0; i < 14; i++)
            {
                Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(10f, 35f);
                ResourceNode.Create(newSociety.center + new Vector3(offset.x, 0f, offset.y), Kind.Piedra);
            }
            AssignTreesTo(newSociety);
        }
    }

    void AssignUnclaimedTrees()
    {
        foreach (Society society in Societies)
            AssignTreesTo(society);
    }

    void AssignTreesTo(Society society)
    {
        foreach (ResourceNode tree in ResourceNode.All.Where(resource => resource != null && resource.IsTree
            && resource.Owner == null && resource.Available
            && society.ContainsPosition(resource.transform.position)).ToList())
        {
            tree.AssignOwner(society);
        }
    }

    void Conquer(Society loser, Society winner)
    {
        PlayerTools.Log(winner.name + " conquistó a " + loser.name);
        List<Unit> survivors = loser.members.ToList();
        winner.food += loser.food;
        winner.stone += loser.stone;
        winner.iron += loser.iron;
        winner.diamond += loser.diamond;
        winner.treasuryGold += loser.treasuryGold;
        winner.totalGoldTax += loser.totalGoldTax;
        winner.totalKills += loser.totalKills;
        for (int i = 0; i < loser.settlementCenters.Count; i++)
        {
            float capturedRadius = i < loser.settlementRadii.Count ? loser.settlementRadii[i] : loser.radius;
            winner.AddCapturedSettlement(loser.settlementCenters[i], capturedRadius);
        }
        winner.conquests += loser.conquests + 1;

        foreach (GameObject structure in loser.structures.ToList())
        {
            if (structure == null) continue;
            ProductionStructure production = structure.GetComponent<ProductionStructure>();
            ResourceNode resource = structure.GetComponent<ResourceNode>();
            if (production != null) production.TransferOwner(winner);
            else if (resource != null) resource.AssignOwner(winner);
            else if (structure.TryGetComponent(out Defense defense)) defense.Transfer(winner);
            else if (structure.TryGetComponent(out CivicBuilding civic)) civic.TransferOwner(winner);
        }
        // También transfiere árboles agotados, que temporalmente no aparecen en structures.
        foreach (ResourceNode tree in ResourceNode.All.Where(resource => resource != null && resource.IsTree
            && resource.Owner == loser).ToList()) tree.AssignOwner(winner);
        loser.TransferCitizenFoodTo(winner);
        Dissolve(loser, false);
        foreach (Unit unit in survivors) winner.Add(unit);
        winner.AssignRoles();
    }

    public static void Dissolve(Society society, bool destroyStructures)
    {
        foreach (Society other in Societies) other.ForgetSociety(society);
        foreach (Unit unit in society.members)
        {
            unit.society = null;
            unit.SetRole(Role.Ninguno);
        }
        society.members.Clear();
        if (destroyStructures)
        {
            foreach (ResourceNode tree in ResourceNode.All.Where(resource => resource != null && resource.IsTree
                && resource.Owner == society).ToList()) tree.AssignOwner(null);
            society.DestroyVisuals();
        }
        else
        {
            // El reino desaparece, pero sus edificios y habitantes ya pertenecen al vencedor.
            society.DestroyBorderOnly();
            society.structures.Clear();
            society.houses.Clear();
        }
        Societies.Remove(society);
    }
    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}