using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum MentalState { Normal, Catatonico, Furioso }

public partial class Unit
{
    public MentalState mentalState { get; private set; }
    float mentalUntil, nextBreakCheck;
    static readonly List<Unit> furious = new List<Unit>();
    static float DaySeconds => 24f * DayNight.SecondsPerGameHour;

    // Refugiado en casa u hospital: no se le puede detectar ni dañar.
    public bool IsProtected =>
        (isSheltered && role == Role.Guerrero && society != null && society.enemies.Count > 0)
        || Hospital.All.Any(h => h != null && h.patients.Contains(this)
            && Vector3.Distance(h.transform.position, transform.position) < 8f);

    public string MentalLabel => mentalState == MentalState.Normal ? activity
        : (mentalState == MentalState.Catatonico ? "CATATÓNICO" : "FURIOSO")
            + $" ({Mathf.Max(0f, mentalUntil - Time.time) / DaySeconds:0.0} días)";

    // Devuelve true si la crisis (propia o ajena) controla a la persona en este frame.
    bool MentalRoutine()
    {
        SimulationBalance b = WorldManager.Balance;
        if (mentalState != MentalState.Normal && Time.time >= mentalUntil) RecoverFromBreak();
        else if (mentalState == MentalState.Normal && Time.time >= nextBreakCheck)
        {
            nextBreakCheck = Time.time + 10f;
            if (Happiness <= b.breakMoodThreshold && Random.value < b.breakChance)
                StartBreak(HasTrait(Trait.Pacifista) || Random.value < .5f ? MentalState.Catatonico : MentalState.Furioso);
        }

        if (mentalState == MentalState.Catatonico)
        {
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 90f); // tirado, sin moverse
            return true;
        }
        if (mentalState == MentalState.Furioso && HasTrait(Trait.Pacifista))
            StartBreak(MentalState.Catatonico);

        if (mentalState == MentalState.Furioso)
        {
            Unit victim = Closest(All, 25f);
            if (victim != null) Assault(victim);
            else Wander(transform.position, 8f);
            return true;
        }

        // Los demás se defienden del furioso.
        furious.RemoveAll(u => u == null || u.mentalState != MentalState.Furioso);
        if (furious.Count == 0 || IsProtected) return WorldActivity();
        Unit threat = Closest(furious, role == Role.Guerrero ? 18f : 8f);
        if (threat == null) return WorldActivity();
        IsSleeping = false;
        Assault(threat);
        return true;
    }

    public void StartBreak(MentalState state)
    {
        SimulationBalance b = WorldManager.Balance;
        if (state == MentalState.Furioso && HasTrait(Trait.Pacifista)) state = MentalState.Catatonico;
        mentalState = state;
        float days = state == MentalState.Catatonico ? Random.Range(b.catatonicDaysMin, b.catatonicDaysMax) : b.furyDays;
        mentalUntil = Time.time + days * DaySeconds;
        IsSleeping = false;
        movingHome = false;
        training = false;
        if (state == MentalState.Furioso)
        {
            furious.Add(this);
            HitFx.Burst(Middle, Color.red, 30, 3f);
        }
        PlayerTools.Log(unitName + (state == MentalState.Furioso ? " entró en furia" : " quedó catatónico"));
    }

    void RecoverFromBreak()
    {
        mentalState = MentalState.Normal;
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        ChangeHappiness(40f);
        nextBreakCheck = Time.time + DaySeconds;
        PlayerTools.Log(unitName + " se recuperó de su crisis");
    }

    Unit Closest(IEnumerable<Unit> units, float range) => units
        .Where(u => u != this && !u.IsProtected && (u.transform.position - transform.position).sqrMagnitude < range * range)
        .OrderBy(u => (u.transform.position - transform.position).sqrMagnitude)
        .FirstOrDefault();

    void Assault(Unit target)
    {
        if (HasTrait(Trait.Pacifista)) return;
        if (!MoveTo(target.transform.position, 2.2f) || cooldown > 0f) return;
        Vector3 direction = target.transform.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(direction);
        cooldown = AttackInterval(false);
        attackAnimTimer = .25f;
        target.TakeDamage(Damage(false), null, this); // sin reino atacante: no captura ni botín
    }
}
