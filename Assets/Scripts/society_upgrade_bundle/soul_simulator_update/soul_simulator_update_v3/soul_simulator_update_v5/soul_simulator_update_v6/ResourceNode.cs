using System.Collections.Generic;
using UnityEngine;

public enum Kind { Vaca, Cerdo, Pez, Piedra, Hierro, Diamante, Arbol, Bayas }

// Recursos naturales. Vacas y cerdos deambulan; los peces marcan zonas de pesca;
// los árboles son objetos destructibles que vuelven a crecer.
public class ResourceNode : MonoBehaviour
{
    public static readonly List<ResourceNode> All = new List<ResourceNode>();

    public Kind kind;
    public Society Owner => owner;
    public bool IsCaveDeposit { get; private set; }
    public void MarkAsCaveDeposit() => IsCaveDeposit = true;
    public ProductionStructure FishingPost { get; set; }

    float remaining;
    float maxRemaining;
    float nextMove;
    float respawnAt;
    Vector3 wanderTarget;
    Transform visuals;
    StructureHealth treeHealth;
    Society owner;
    bool depleted;

    public bool Available => !depleted && remaining > .01f;
    public bool IsAnimal => kind == Kind.Vaca || kind == Kind.Cerdo;
    public bool IsFood => IsAnimal || kind == Kind.Pez || kind == Kind.Bayas;
    public bool IsMineral => kind == Kind.Piedra || kind == Kind.Hierro || kind == Kind.Diamante;
    public bool IsTree => kind == Kind.Arbol;
    public float Remaining => remaining;

    public static ResourceNode Create(Vector3 position)
    {
        Kind[] foodKinds = { Kind.Vaca, Kind.Cerdo, Kind.Pez, Kind.Bayas };
        return Create(position, foodKinds[Random.Range(0, foodKinds.Length)]);
    }

    public static ResourceNode Create(Vector3 position, Kind resourceKind)
    {
        GameObject root = new GameObject(resourceKind.ToString());
        root.transform.position = position;
        ResourceNode node = root.AddComponent<ResourceNode>();
        node.Configure(resourceKind);
        All.Add(node);
        return node;
    }

    void Configure(Kind resourceKind)
    {
        kind = resourceKind;
        maxRemaining = kind switch
        {
            Kind.Vaca => 1f,
            Kind.Cerdo => 1f,
            Kind.Pez => 1f,
            Kind.Piedra => 100f,
            Kind.Hierro => 75f,
            Kind.Diamante => 35f,
            Kind.Arbol => 100f,
            Kind.Bayas => 12f,
            _ => 20f
        };
        remaining = maxRemaining;
        wanderTarget = transform.position;
        visuals = new GameObject("Visuales").transform;
        visuals.SetParent(transform, false);

        switch (kind)
        {
            case Kind.Vaca: BuildCow(); break;
            case Kind.Cerdo: BuildPig(); break;
            case Kind.Pez: BuildFishingZone(); break;
            case Kind.Piedra: BuildRock(new Color(.42f, .43f, .42f)); break;
            case Kind.Hierro: BuildRock(new Color(.35f, .32f, .29f)); BuildOreVeins(new Color(.75f, .42f, .22f)); break;
            case Kind.Diamante: BuildRock(new Color(.15f, .55f, .72f)); BuildOreVeins(new Color(.35f, .9f, 1f)); break;
            case Kind.Arbol: BuildTree(); break;
            case Kind.Bayas: BuildBerryBush(); break;
        }

        if (kind == Kind.Arbol)
        {
            treeHealth = gameObject.AddComponent<StructureHealth>();
            treeHealth.Initialize(null, 45f);
        }
    }

    void Update()
    {
        if ((kind == Kind.Arbol || kind == Kind.Bayas) && depleted && Time.time >= respawnAt)
        {
            depleted = false;
            remaining = maxRemaining;
            if (visuals) visuals.gameObject.SetActive(true);
            if (kind == Kind.Arbol)
            {
                if (treeHealth) treeHealth.ResetHealth(45f);
                if (owner != null) owner.RegisterStructure(gameObject, false);
            }
        }

        if (!Available) return;
        if (!IsAnimal) return;

        if (Time.time >= nextMove)
        {
            nextMove = Time.time + Random.Range(2.5f, 6f);
            Vector2 offset = Random.insideUnitCircle * 7f;
            wanderTarget = transform.position + new Vector3(offset.x, 0f, offset.y);
            wanderTarget.x = Mathf.Clamp(wanderTarget.x, -WorldManager.Half + 5f, WorldManager.Half - 5f);
            wanderTarget.z = Mathf.Clamp(wanderTarget.z, -WorldManager.Half + 5f, WorldManager.Half - 5f);
        }

        Vector3 direction = wanderTarget - transform.position;
        if (direction.sqrMagnitude > .15f)
        {
            transform.position = Vector3.MoveTowards(transform.position, wanderTarget, 1.4f * Time.deltaTime);
            direction.y = 0f;
            if (direction.sqrMagnitude > .01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 4f * Time.deltaTime);
        }
    }

    public void AssignOwner(Society society)
    {
        if (!IsTree) return;
        if (owner == society)
        {
            if (!depleted && owner != null) owner.RegisterStructure(gameObject, false);
            return;
        }
        if (owner != null) owner.UnregisterStructure(gameObject, false);
        owner = society;
        if (!depleted && owner != null) owner.RegisterStructure(gameObject, false);
        if (treeHealth) treeHealth.Initialize(owner, 45f);
    }

    public void DepleteTree()
    {
        if (!IsTree || depleted) return;
        depleted = true;
        remaining = 0f;
        respawnAt = Time.time + Random.Range(100f, 150f);
        if (visuals) visuals.gameObject.SetActive(false);
        if (owner != null) owner.UnregisterStructure(gameObject, false);
    }

    void BuildCow()
    {
        Color white = new Color(.88f, .86f, .78f);
        Color dark = new Color(.18f, .17f, .15f);
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .72f, 0f), new Vector3(1.25f, .82f, 1.8f), white);
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 1.38f, .78f), new Vector3(.62f, .62f, .62f), white);
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(-.38f, .9f, -.25f), new Vector3(.42f, .22f, .42f), dark);
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(.35f, 1.05f, .18f), new Vector3(.32f, .2f, .32f), dark);
        for (int i = 0; i < 4; i++)
        {
            float x = i % 2 == 0 ? -.38f : .38f;
            float z = i < 2 ? -.55f : .55f;
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(x, .28f, z), new Vector3(.18f, .58f, .18f), white);
        }
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 1.78f, 1.02f), new Vector3(.1f, .25f, .1f), new Color(.8f, .7f, .55f));
    }

    void BuildPig()
    {
        Color pink = new Color(.92f, .48f, .55f);
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .66f, 0f), new Vector3(1.15f, .8f, 1.45f), pink);
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 1.12f, .66f), new Vector3(.62f, .58f, .62f), pink);
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 1.08f, 1.02f), new Vector3(.3f, .1f, .3f), new Color(.72f, .28f, .36f));
        for (int i = 0; i < 4; i++)
        {
            float x = i % 2 == 0 ? -.35f : .35f;
            float z = i < 2 ? -.42f : .42f;
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(x, .22f, z), new Vector3(.2f, .42f, .2f), pink);
        }
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .88f, -.83f), new Vector3(.08f, .22f, .08f), pink);
    }

    void BuildFishingZone()
    {
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .025f, 0f), new Vector3(5.5f, .05f, 5.5f), new Color(.12f, .42f, .78f));
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .06f, 0f), new Vector3(3.8f, .035f, 3.8f), new Color(.2f, .62f, .88f));
        for (int i = 0; i < 5; i++)
        {
            Vector2 p = Random.insideUnitCircle * 1.8f;
            GameObject fish = WorldManager.Part(visuals, PrimitiveType.Cube,
                new Vector3(p.x, .2f, p.y), new Vector3(.55f, .16f, .25f), new Color(.92f, .78f, .35f));
            fish.transform.localRotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        }
    }

    void BuildRock(Color color)
    {
        GameObject rock = WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0, .7f, 0),
            new Vector3(Random.Range(1.1f, 1.8f), Random.Range(1f, 1.7f), Random.Range(1.1f, 1.8f)), color);
        rock.transform.localRotation = Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(0f, 360f), Random.Range(-12f, 12f));
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(.15f, 1.5f, .1f), new Vector3(.65f, .6f, .7f), color * 1.15f);
    }

    void BuildOreVeins(Color color)
    {
        for (int i = 0; i < 3; i++)
        {
            Vector3 p = new Vector3(Random.Range(-.45f, .45f), Random.Range(.35f, 1.15f), Random.Range(-.5f, .5f));
            GameObject vein = WorldManager.Part(visuals, PrimitiveType.Cube, p, new Vector3(.12f, .35f, .12f), color);
            vein.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(-35f, 35f));
        }
    }

    void BuildTree()
    {
        Color bark = new Color(.3f, .17f, .08f);
        Color leaves = new Color(.12f, .38f, .12f);
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 1f, 0f), new Vector3(.45f, 2f, .45f), bark);
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 2.5f, 0f), new Vector3(2.4f, 2.4f, 2.4f), leaves);
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(.7f, 2.2f, .4f), new Vector3(1.4f, 1.4f, 1.4f), leaves * 1.1f);
    }

    void BuildBerryBush()
    {
        Color green = new Color(.12f, .34f, .12f);
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .45f, 0f), new Vector3(1.1f, .8f, 1.1f), green);
        for (int i = 0; i < 5; i++)
        {
            Vector2 p = Random.insideUnitCircle * .45f;
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(p.x, .7f, p.y), Vector3.one * .16f, new Color(.7f, .08f, .12f));
        }
    }

    // Devuelve lo recolectado. Las bayas se regeneran; los animales desaparecen al ser capturados.
    public float Harvest(float amount)
    {
        if (!Available || amount <= 0f) return 0f;
        if (IsAnimal) return 0f;

        float gathered = Mathf.Min(amount, remaining);
        remaining -= gathered;
        if (IsMineral && Climate.Drought) gathered *= .5f; // la sequía afecta la minería
        if (remaining <= .01f && kind == Kind.Bayas)
        {
            depleted = true;
            respawnAt = Time.time + 90f;
            if (visuals) visuals.gameObject.SetActive(false);
        }
        else if (remaining <= .01f && IsMineral)
        {
            if (visuals) visuals.gameObject.SetActive(false);
        }
        return gathered;
    }

    public void Remove()
    {
        if (IsTree) { DepleteTree(); return; }
        depleted = true;
        remaining = 0f;
        All.Remove(this);
        if (gameObject) Destroy(gameObject);
    }

    void OnDestroy()
    {
        All.Remove(this);
    }
}
