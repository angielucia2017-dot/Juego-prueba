using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum Creed { Guerra, Cosecha, Muerte }

// kind: 0 templo, 1 cárcel
public class Building : MonoBehaviour
{
    public static readonly List<Building> All = new List<Building>();
    public Society owner;
    public int kind;

    public static Building Get(Society society, int kind)
    {
        Building found = All.FirstOrDefault(b => b.owner == society && b.kind == kind);
        if (found != null || !Placement.TryFindSpot(society, StructureKind.Casa, out Vector3 spot)) return found;
        var root = new GameObject(kind == 0 ? "Templo" : "Cárcel");
        root.transform.position = spot;
        if (kind == 0)
        {
            WorldManager.Part(root.transform, PrimitiveType.Cube, Vector3.up * 1.5f, new Vector3(5f, 3f, 5f), Color.white);
            WorldManager.Part(root.transform, PrimitiveType.Cube, Vector3.up * 4.5f, new Vector3(1.2f, 3f, 1.2f), society.color);
        }
        else
            for (int i = -2; i <= 2; i++)
                for (int side = -1; side <= 1; side += 2)
                    WorldManager.Part(root.transform, PrimitiveType.Cube, new Vector3(i, 1.2f, side * 2f), new Vector3(.2f, 2.4f, .2f), Color.gray);
        found = root.AddComponent<Building>();
        found.owner = society;
        found.kind = kind;
        root.AddComponent<StructureHealth>().Initialize(society, 600f);
        All.Add(found);
        return found;
    }

    void Update() { if (!WorldManager.Societies.Contains(owner)) Destroy(gameObject); }
    void OnDestroy() => All.Remove(this);
}

public static class Faith
{
    static readonly Dictionary<Society, Creed> creeds = new Dictionary<Society, Creed>();
    static readonly Dictionary<Society, float> buffs = new Dictionary<Society, float>();

    public static Creed Of(Society s) => creeds.TryGetValue(s, out Creed c) ? c : creeds[s] = (Creed)Random.Range(0, 3);
    public static void Bless(Society s, float seconds) => buffs[s] = Time.time + seconds;
    public static float DamageBuff(Society s) => s != null && buffs.TryGetValue(s, out float until) && Time.time < until ? 1.15f : 1f;

    // Un guerrero caído en guerra es un mártir: bendice a los suyos.
    public static void OnDeath(Unit victim)
    {
        Society s = victim.society;
        if (s == null || victim.role != Role.Guerrero || s.enemies.Count == 0 || DamageBuff(s) > 1f) return;
        Bless(s, 60f);
        foreach (Unit u in s.members) u.ChangeHappiness(5f);
        PlayerTools.Log(victim.unitName + " es venerado como mártir de " + s.name);
    }
}

// Corre antes que WorldManager para que el último batallón se forme antes de dar la guerra por perdida.
[DefaultExecutionOrder(-100)]
public class CivicSystem : MonoBehaviour
{
    readonly HashSet<Society> lastStand = new HashSet<Society>();
    float next;
    int lastRitual = -1;

    [RuntimeInitializeOnLoadMethod]
    static void Boot() => new GameObject("Sociedad civil").AddComponent<CivicSystem>();

    void Update()
    {
        foreach (Society s in WorldManager.Societies)
        {
            if (s.enemies.Count == 0) { lastStand.Remove(s); continue; }
            if (!lastStand.Contains(s) && (s.Warriors > 0 || s.members.Count == 0)) continue;
            if (lastStand.Add(s)) PlayerTools.Log(s.name + ": ¡último batallón, todos a las armas!");
            foreach (Unit u in s.members.ToList())
            {
                if (u.role == Role.Guerrero) continue;
                u.SetPermanentMiner(false);
                u.SetRole(Role.Guerrero);
            }
        }

        if (Time.time < next) return;
        next = Time.time + 10f;
        int day = Mathf.FloorToInt((8f + Time.time / DayNight.SecondsPerGameHour) / 24f);
        bool newDay = day != lastRitual;
        lastRitual = day;

        foreach (Society s in WorldManager.Societies.ToList())
        {
            if (newDay) DailyFaith(s);
            Crime(s);
            Migration(s);
        }
    }

    void DailyFaith(Society s)
    {
        if (Random.value < .15f) // corrupción
        {
            s.treasuryGold *= .85f;
            PlayerTools.Log("Corrupción en el gobierno de " + s.name);
        }
        if (s.treasuryGold < 100f && !Building.All.Any(b => b.owner == s && b.kind == 0)) return;
        bool isNew = !Building.All.Any(b => b.owner == s && b.kind == 0);
        if (Building.Get(s, 0) == null) return;
        if (isNew) s.treasuryGold -= 100f;

        Creed creed = Faith.Of(s);
        if (creed == Creed.Guerra) Faith.Bless(s, 240f);
        else if (creed == Creed.Cosecha) s.food += s.members.Count * 2f;
        else foreach (Unit u in s.members) u.ChangeHappiness(10f);
        PlayerTools.Log($"{s.name} celebra un ritual al dios de la {creed}");

        Society heretic = WorldManager.Societies.FirstOrDefault(o => o != s && Faith.Of(o) != creed && o.Warriors > 0);
        if (heretic != null && s.state == State.Listo && s.enemies.Count == 0 && Random.value < .15f)
        {
            PlayerTools.Log(s.name + " declara guerra santa contra los herejes de " + heretic.name);
            s.DeclareWar(heretic, true);
        }
    }

    void Crime(Society s)
    {
        SimulationBalance balance = WorldManager.Balance;
        foreach (Unit u in s.members.ToList())
        {
            if (u == null || u.Happiness >= balance.crimeHappinessThreshold || u.role == Role.Gobierno
                || Random.value > balance.crimeAttemptChancePerCheck) continue;

            Unit victim = s.members.FirstOrDefault(v => v != u
                && u.OpinionOf(v) <= balance.assassinationOpinionThreshold);
            bool murdered = victim != null
                && Random.value < balance.assassinationChanceWhenGrudgeTargetExists;

            if (murdered)
            {
                PlayerTools.Log(u.unitName + " asesinó a " + victim.unitName + " por venganza");
                SocialSystem.OnKill(u, victim); // sus familiares lo recordarán
                victim.Die();
            }
            else
            {
                s.food -= Mathf.Min(3f, s.food);
                u.ChangeHappiness(10f);
                PlayerTools.Log(u.unitName + " robó comida");
            }

            if (s.Warriors == 0) continue;
            if (Random.value < balance.criminalExecutionChance)
            {
                PlayerTools.Log(u.unitName + " fue ejecutado");
                u.Die();
            }
            else
            {
                Building prison = Building.Get(s, 1);
                if (prison != null) u.Arrest(prison.transform.position, murdered ? 200f : 60f);
            }
        }
    }

    void Migration(Society s)
    {
        if (Random.value > .3f) return;
        bool war = s.enemies.Count > 0;
        bool hungry = s.food < s.members.Count;
        List<Unit> unhappy = s.members.Where(u => u.role != Role.Gobierno && !u.Migrating && u.CanEmigrate && u.Happiness < (war ? 25f : 35f)).ToList();
        if (unhappy.Count == 0 && !hungry) return;

        List<Unit> group = unhappy;
        if (group.Count < 3) // se va una familia entera
        {
            Unit head = unhappy.FirstOrDefault() ?? s.members.FirstOrDefault(u => u.role != Role.Gobierno);
            if (head == null || head.family == null) return;
            group = head.family.members.Where(u => u != null && u.society == s && u.role != Role.Gobierno && !u.Migrating && u.CanEmigrate).ToList();
        }
        if (group.Count == 0 || group.Count > s.members.Count / 2) return;

        SimulationBalance balance = WorldManager.Balance;
        bool canRebel = balance.enableRebellions && group.Count >= Mathf.Max(8, balance.minimumRebellionMembers);
        Society refuge = WorldManager.Societies.FirstOrDefault(o => o != s && !s.enemies.ContainsKey(o) && o.food > o.members.Count * 2f);
        if (canRebel) refuge = null; // solo grupos suficientemente grandes pueden fundar un reino
        if (refuge == null && !canRebel) return;

        Vector3 goal = refuge != null ? refuge.center : FreeLand();
        foreach (Unit u in group) u.Emigrate(goal, refuge);
        PlayerTools.Log($"{group.Count} de {s.name} " + (war ? "desertan" : "emigran") + (refuge != null ? " a " + refuge.name : " para fundar su propio reino"));
    }

    static Vector3 FreeLand()
    {
        Vector3 best = Vector3.zero;
        float clearance = float.MinValue;
        for (int i = 0; i < 30; i++)
        {
            Vector2 r = Random.insideUnitCircle * 170f;
            var p = new Vector3(r.x, 0f, r.y);
            float free = WorldManager.Societies.Min(s => Vector3.Distance(p, s.center) - s.radius);
            if (free > clearance) { clearance = free; best = p; }
        }
        return best;
    }
}

public partial class Unit
{
    float jailedUntil;
    Vector3 jailSpot, migrateTo;
    Society refuge;
    public bool Migrating { get; private set; }
    float nextEmigrationAllowedAt;
    public bool CanEmigrate => Time.time >= nextEmigrationAllowedAt;

    public void Arrest(Vector3 spot, float seconds) { jailSpot = spot; jailedUntil = Time.time + seconds; }
    public void Emigrate(Vector3 goal, Society destination)
    {
        if (!CanEmigrate || Migrating) return;
        migrateTo = goal;
        refuge = destination;
        Migrating = true;
        nextEmigrationAllowedAt = Time.time + Mathf.Max(0f, WorldManager.Balance.emigrationCooldownSeconds);
    }

    bool CivicActivity()
    {
        if (Time.time < jailedUntil) { activity = "Preso en la cárcel"; MoveTo(jailSpot, 1f); return true; }
        if (!Migrating) return false;
        activity = "Emigrando";
        if (!MoveTo(migrateTo, 3f)) return true;
        Migrating = false;
        if (refuge != null && WorldManager.Societies.Contains(refuge)) refuge.Add(this);
        else if (society != null)
        {
            Society old = society;
            old.members.Remove(this);
            society = null; // sin reino: WorldManager funda uno al juntarse 3
            SetPermanentMiner(false);
            SetRole(Role.Ninguno);
            old.AssignRoles();
        }
        return true;
    }
}
