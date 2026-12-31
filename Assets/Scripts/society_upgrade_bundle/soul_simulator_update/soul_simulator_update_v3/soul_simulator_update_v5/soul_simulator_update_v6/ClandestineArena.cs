using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class ClandestineArena : MonoBehaviour
{
    public static readonly List<ClandestineArena> All = new List<ClandestineArena>();
    public Society owner;
    public readonly List<Unit> fighters = new List<Unit>();
    public readonly List<Unit> spectators = new List<Unit>();
    int fightDay = -1, fightsToday;
    float nextFight, fightStarted;

    public static ClandestineArena Create(Society society, Vector3 position)
    {
        var root = new GameObject("Arena Clandestina");
        root.transform.position = Placement.Resolve(society, 5f, position);
        var arena = root.AddComponent<ClandestineArena>();
        arena.owner = society;
        // Suelo plano y una sola cuerda baja: se ve todo lo que pasa dentro.
        WorldManager.Part(root.transform, PrimitiveType.Cube, new Vector3(0f, .05f, 0f), new Vector3(9f, .1f, 9f), new Color(.55f, .38f, .22f));
        for (int i = 0; i < 4; i++)
        {
            Quaternion turn = Quaternion.Euler(0f, i * 90f, 0f);
            WorldManager.Part(root.transform, PrimitiveType.Cube, turn * new Vector3(4.5f, .7f, 4.5f), new Vector3(.25f, 1.4f, .25f), society.color);
            var rope = WorldManager.Part(root.transform, PrimitiveType.Cube, turn * new Vector3(0f, .6f, 4.5f), new Vector3(9f, .08f, .08f), Color.white);
            rope.transform.localRotation = turn;
        }
        root.AddComponent<StructureHealth>().Initialize(society, 600f);
        All.Add(arena);
        return arena;
    }

    // La arena elige a su gente sola; el ocio normal ya no apunta aquí.
    public bool HasSpaceForSpectator() => false;
    public bool NeedsFighters() => false;
    public void AddFighter(Unit unit) { }
    public void AddSpectator(Unit unit) { }
    public void RemoveFighter(Unit unit) { }
    public void RemoveSpectator(Unit unit) { }

    void Update()
    {
        if (owner == null) return;
        if (fighters.Count > 0) { RunFight(); return; }

        int day = Mathf.FloorToInt((8f + Time.time / DayNight.SecondsPerGameHour) / 24f);
        if (day != fightDay) { fightDay = day; fightsToday = 0; }
        // Un día sí y otro no, máximo 2 peleas.
        if (day % 2 != 0 || fightsToday >= 2 || Time.time < nextFight || owner.enemies.Count > 0
            || DayNight.Hour < 12f || DayNight.Hour >= 21f) return;
        nextFight = Time.time + 20f;

        var ready = owner.members.Where(u => u != null && u.role == Role.Guerrero && u.mentalState == MentalState.Normal
            && u.Hp >= u.MaxHp * .8f).OrderBy(u => Random.value).Take(2).ToList();
        if (ready.Count < 2) return;
        fighters.AddRange(ready);
        spectators.AddRange(owner.members.Where(u => u != null && !ready.Contains(u) && u.role != Role.Gobierno
            && u.mentalState == MentalState.Normal).OrderByDescending(u => u.role == Role.Guerrero).Take(12));
        fightsToday++;
        fightStarted = Time.time;
        PlayerTools.Log($"¡Pelea en {owner.name}! {ready[0].unitName} vs {ready[1].unitName}");
    }

    void RunFight()
    {
        bool cancel = owner.enemies.Count > 0 || fighters.Any(f => f == null) || Time.time - fightStarted > 90f;
        Unit loser = cancel ? null : fighters.FirstOrDefault(f => f.Hp < f.MaxHp * .5f);
        if (!cancel && loser == null) return;
        if (loser != null)
        {
            float gain = WorldManager.Balance.arenaTrainingSeconds;
            foreach (Unit f in fighters) { f.AddArenaTraining(gain); f.ChangeHappiness(f == loser ? 8f : 25f); }
            foreach (Unit s in spectators)
                if (s != null) { s.AddArenaTraining(gain * .5f); s.ChangeHappiness(s.role == Role.Guerrero ? 25f : 10f); }
            PlayerTools.Log(fighters.First(f => f != loser).unitName + " ganó la pelea contra " + loser.unitName);
        }
        fighters.Clear();
        spectators.Clear();
    }

    void OnGUI()
    {
        Camera view = Camera.main;
        if (!view) return;
        foreach (Unit f in fighters)
        {
            if (f == null) continue;
            Vector3 p = view.WorldToScreenPoint(f.transform.position + Vector3.up * 3.2f);
            if (p.z <= 0f) continue;
            GUI.Box(new Rect(p.x - 55f, Screen.height - p.y, 110f, 22f), $"{f.unitName} {f.Hp / f.MaxHp * 100f:0}%");
        }
    }

    public void TransferOwner(Society newOwner)
    {
        if (newOwner == null || newOwner == owner) return;
        if (owner != null) owner.UnregisterStructure(gameObject, false);
        owner = newOwner;
        owner.RegisterStructure(gameObject, false);
    }

    void OnDestroy()
    {
        All.Remove(this);
        if (owner != null) owner.UnregisterStructure(gameObject, false);
    }
}
