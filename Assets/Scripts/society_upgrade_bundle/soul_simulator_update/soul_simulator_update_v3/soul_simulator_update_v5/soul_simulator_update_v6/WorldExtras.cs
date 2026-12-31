using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class Bonfire : MonoBehaviour
{
    public static readonly List<Bonfire> All = new List<Bonfire>();
    public Society owner;
    float nextSpark;

    public static void Create(Society society, Vector3 position)
    {
        var root = new GameObject("Fogata");
        root.transform.position = position;
        for (int i = 0; i < 3; i++)
            WorldManager.Part(root.transform, PrimitiveType.Cube, new Vector3(0f, .2f, 0f), new Vector3(1.8f, .25f, .25f), new Color(.35f, .2f, .1f))
                .transform.localRotation = Quaternion.Euler(0f, i * 60f, 0f);
        var fire = root.AddComponent<Bonfire>();
        fire.owner = society;
        All.Add(fire);
    }

    void Update()
    {
        if (Time.time < nextSpark) return;
        nextSpark = Time.time + .15f;
        HitFx.Burst(transform.position + Vector3.up * .5f, new Color(1f, Random.Range(.3f, .7f), 0f), 3, 1.2f);
    }

    void OnDestroy() => All.Remove(this);
}

public class Zombie : MonoBehaviour
{
    public static readonly List<Zombie> All = new List<Zombie>();
    static readonly float[] BiteChance = { .1f, .2f, .35f, .55f, .75f };
    public float hp = 120f;
    float nextBite;

    public static void Create(Vector3 position)
    {
        var root = new GameObject("Zombie");
        root.transform.position = position;
        var skin = new Color(.35f, .6f, .25f);
        WorldManager.Part(root.transform, PrimitiveType.Cube, new Vector3(0f, .9f, 0f), new Vector3(.8f, 1.2f, .5f), new Color(.2f, .25f, .2f));
        WorldManager.Part(root.transform, PrimitiveType.Cube, new Vector3(0f, 1.8f, 0f), Vector3.one * .6f, skin);
        for (int side = -1; side <= 1; side += 2)
            WorldManager.Part(root.transform, PrimitiveType.Cube, new Vector3(side * .45f, 1.3f, .45f), new Vector3(.2f, .2f, .9f), skin);
        All.Add(root.AddComponent<Zombie>());
    }

    void Update()
    {
        if (hp <= 0f) { HitFx.Burst(transform.position + Vector3.up, Color.green, 30, 3f); Destroy(gameObject); return; }
        Unit prey = Unit.All.Where(u => u != null && !u.IsProtected && !u.Infected)
            .OrderBy(u => (u.transform.position - transform.position).sqrMagnitude).FirstOrDefault();
        if (prey == null) return;
        transform.LookAt(new Vector3(prey.transform.position.x, transform.position.y, prey.transform.position.z));
        if (Vector3.Distance(transform.position, prey.transform.position) > 1.8f)
            transform.position = Vector3.MoveTowards(transform.position, prey.transform.position, 3.2f * Time.deltaTime);
        else if (Time.time >= nextBite)
        {
            nextBite = Time.time + 2f;
            if (Random.value < BiteChance[Mathf.Clamp(3 - prey.ArmorRank, 0, 4)]) prey.Infect();
        }
    }

    void OnDestroy() => All.Remove(this);
}

// Se crea solo al dar Play. Tecla Z: zombie donde apunta el ratón.
public class ExtrasSystem : MonoBehaviour
{
    float next;
    bool wasNight;

    [RuntimeInitializeOnLoadMethod]
    static void Boot() => new GameObject("Extras").AddComponent<ExtrasSystem>();

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Z) && Camera.main)
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance)) Zombie.Create(ray.GetPoint(distance));
        }
        if (Time.time < next) return;
        next = Time.time + 5f;

        if (DayNight.Night && !wasNight)
            for (int i = 0; i < WorldManager.Balance.zombiesPerNight; i++)
            {
                Vector2 edge = Random.insideUnitCircle.normalized * 170f;
                Zombie.Create(new Vector3(edge.x, 0f, edge.y));
            }
        wasNight = DayNight.Night;

        foreach (Society society in WorldManager.Societies)
            if (Bonfire.All.Count(f => f.owner == society) < 1 + society.members.Count / 25
                && Placement.TryFindSpot(society, StructureKind.PuestoPesca, out Vector3 spot))
                Bonfire.Create(society, spot);
    }
}

public partial class Unit
{
    float infectedUntil;
    string activity;
    public bool Infected => infectedUntil > 0f;
    public int ArmorRank => armored ? weaponTier : -1;
    public void Infect()
    {
        infectedUntil = Time.time + WorldManager.Balance.zombieTurnSeconds;
        PlayerTools.Log(unitName + " fue mordido por un zombie");
    }
    public void AddArenaTraining(float seconds)
    {
        swordTrainingSeconds += seconds;
        if (TotalTrainingSeconds >= WorldManager.Balance.trainingSecondsForStrong && !Has(Trait.Fuerte)) ToggleTrait(Trait.Fuerte);
    }

    // Zombies, peleas y fogatas. Devuelve true si controlan a la persona.
    bool WorldActivity()
    {
        activity = null;
        if (CivicActivity()) return true;
        if (Infected && Time.time >= infectedUntil)
        {
            Vector3 p = transform.position;
            PlayerTools.Log(unitName + " se convirtió en zombie");
            Die();
            Zombie.Create(p);
            return true;
        }

        float sight = role == Role.Guerrero ? 18f : 3f;
        Zombie zombie = Zombie.All.FirstOrDefault(z => Vector3.Distance(z.transform.position, transform.position) < sight);
        if (zombie != null && !IsProtected)
        {
            activity = "Luchando contra un zombie";
            IsSleeping = false;
            if (MoveTo(zombie.transform.position, 2f) && cooldown <= 0f)
            {
                cooldown = AttackInterval(false);
                attackAnimTimer = .25f;
                zombie.hp -= Damage(false);
                HitFx.Burst(zombie.transform.position + Vector3.up, Color.green, 8, 2f);
            }
            return true;
        }

        if (society == null || society.enemies.Count > 0) return false;

        foreach (ClandestineArena arena in ClandestineArena.All)
        {
            int side = arena.fighters.IndexOf(this);
            int seat = arena.spectators.IndexOf(this);
            if (side < 0 && seat < 0) continue;
            IsSleeping = false;
            Vector3 center = arena.transform.position;
            if (seat >= 0)
            {
                activity = "Viendo una pelea";
                float angle = seat / 12f * Mathf.PI * 2f;
                if (MoveTo(center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 6.5f, .5f))
                {
                    transform.rotation = Quaternion.LookRotation(new Vector3(center.x - transform.position.x, 0f, center.z - transform.position.z));
                    if (Random.value < Time.deltaTime * .5f) attackAnimTimer = .25f; // vitorea
                }
                return true;
            }
            activity = "PELEANDO en la arena";
            if (arena.fighters.Count < 2) return true;
            Unit rival = arena.fighters[1 - side];
            if (rival == null || !MoveTo(center + Vector3.right * (side == 0 ? -1.3f : 1.3f), .4f)) return true;
            transform.rotation = Quaternion.LookRotation(Vector3.right * (side == 0 ? 1f : -1f));
            if (cooldown > 0f || Vector3.Distance(transform.position, rival.transform.position) > 4f) return true;
            cooldown = AttackInterval(false) * Random.Range(.8f, 1.3f);
            attackAnimTimer = .25f;
            if (Random.value < GetMissChance(rival, true)) { HitFx.ShowMissText(rival.transform.position); return true; }
            float damage = WorldManager.Balance.unarmedDamage + SwordMastery;
            int part = Random.Range(0, 6);
            if (rival.PartHp(part) > damage * 3f) rival.DamagePart(part, damage * 3f); // a puños no se pierde nada
            rival.bruises[part]++;
            HitFx.Burst(rival.Middle, new Color(1f, .85f, .3f), 14, 3f);
            return true;
        }

        if (DayNight.Hour < 19f || DayNight.Hour >= 22f || (GetInstanceHashBit())) return false;
        Bonfire fire = Bonfire.All.FirstOrDefault(f => f.owner == society);
        if (fire == null) return false;
        activity = "Pasando el rato en la fogata";
        float a = society.members.IndexOf(this) * 2.4f;
        if (MoveTo(fire.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3f, .5f))
            ChangeHappiness(.3f * Time.deltaTime);
        return true;
    }

    bool GetInstanceHashBit() => (GetHashCode() & 1) == 0; // la mitad va a la fogata cada noche
}