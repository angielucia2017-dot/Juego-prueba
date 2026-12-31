using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum MemoryKind
{
    Charla, Insulto, ComidaCompartida, LuchaJuntos, SalvoMiVida, MataronSerQuerido, VioMorir, NacioHijo,
    Cita, Rechazo, Ruptura, Infidelidad, Celos, Pelea, Envidia, Herencia, RencorFamiliar
}
public enum BondType { Enemigo, Rival, Neutral, Conocido, Amigo, AmigoCercano, Familia, Pareja, Amorio }
public enum Personality { Amable, Abrasivo, Celoso, Coqueto, Leal, Envidioso }
public enum Romance { Soltero, Novios, Comprometidos, Casados }

public class SocialMemory
{
    public MemoryKind kind;
    public float delta, createdAt, duration;
    public float Weight => delta * Mathf.Clamp01(1f - (Time.time - createdAt) / duration);
}

public partial class Unit
{
    // Cambio de opinión, segundos que dura y cuántos recuerdos iguales se acumulan (mismo orden que MemoryKind).
    static readonly (float delta, float duration, int stacks)[] MemoryRules =
    {
        (8f, 300f, 4), (-20f, 600f, 3), (5f, 200f, 3), (15f, 900f, 3), (40f, 1800f, 1), (-80f, 3600f, 2), (-10f, 1200f, 3), (30f, 3600f, 1),
        (12f, 600f, 4), (-15f, 600f, 2), (-35f, 1500f, 1), (-60f, 2400f, 1), (-25f, 900f, 2), (-25f, 900f, 3), (-6f, 600f, 3), (-20f, 1800f, 1), (-8f, 900f, 3)
    };

    public readonly Dictionary<Unit, List<SocialMemory>> memories = new Dictionary<Unit, List<SocialMemory>>();
    readonly List<(string text, float value, float until)> thoughts = new List<(string, float, float)>();
    Personality[] personality;
    public Unit Lover { get; private set; }
    public Romance Stage { get; private set; }
    float stageSince;

    public Personality[] Personalities
    {
        get
        {
            if (personality == null)
            {
                var first = (Personality)Random.Range(0, 6);
                var second = (Personality)Random.Range(0, 6);
                if ((first == Personality.Amable && second == Personality.Abrasivo) || (first == Personality.Abrasivo && second == Personality.Amable)) second = first;
                personality = first == second ? new[] { first } : new[] { first, second };
            }
            return personality;
        }
    }
    bool Is(Personality p) => Personalities.Contains(p);

    // Pensamiento: cambia el ánimo una vez y queda visible un tiempo.
    public void Think(string text, float value, float seconds = 240f)
    {
        thoughts.RemoveAll(t => t.text == text);
        thoughts.Add((text, value, Time.time + seconds));
        ChangeHappiness(value);
    }

    public void Remember(Unit other, MemoryKind kind)
    {
        if (other == null || other == this) return;
        if (!memories.TryGetValue(other, out List<SocialMemory> list)) memories[other] = list = new List<SocialMemory>();
        list.RemoveAll(m => m.Weight == 0f);
        var rule = MemoryRules[(int)kind];
        if (list.Count(m => m.kind == kind) >= rule.stacks) list.Remove(list.First(m => m.kind == kind));
        list.Add(new SocialMemory { kind = kind, delta = rule.delta, duration = rule.duration, createdAt = Time.time });
    }

    bool IsBloodKin(Unit o) => o != null && (o == ParentA || o == ParentB || o.ParentA == this || o.ParentB == this
        || (HasParents && o.HasParents && (o.ParentA == ParentA || o.ParentA == ParentB || o.ParentB == ParentA || o.ParentB == ParentB)));

    public bool IsRelative(Unit o) => o != null && (IsBloodKin(o) || (family != null && o.family == family));

    // Química oculta de cada pareja de personas, entre -30 y 30.
    int Chemistry(Unit o)
    {
        int hash = unchecked(Mathf.Min(GetHashCode(), o.GetHashCode()) * 397 ^ Mathf.Max(GetHashCode(), o.GetHashCode()));
        return Mathf.Abs(hash % 61) - 30;
    }

    public float OpinionOf(Unit other)
    {
        if (other == null || other == this) return 0f;
        bool relative = IsRelative(other);
        bool met = memories.TryGetValue(other, out List<SocialMemory> list);
        if (!relative && !met) return 0f;

        float total = Chemistry(other) * .7f + (Lover == other ? 40f : relative ? 25f : 0f);
        if (other.FavoriteFoodIndex == FavoriteFoodIndex) total += 4f;
        if (other.FavoriteLeisureName == FavoriteLeisureName) total += 6f;
        if (other.Is(Personality.Amable)) total += 10f;
        if (other.Is(Personality.Abrasivo)) total -= 12f;
        if (other.HasTrait(Trait.Sanguinario)) total += HasTrait(Trait.Sanguinario) ? 10f : -12f;
        if (other.HasTrait(Trait.Gloton)) total -= 5f;
        if (met) foreach (SocialMemory m in list) total += m.Weight;
        return Mathf.Clamp(total, -100f, 100f);
    }

    public BondType BondWith(Unit other)
    {
        if (Lover == other) return Stage == Romance.Casados ? BondType.Pareja : BondType.Amorio;
        float o = OpinionOf(other);
        if (IsRelative(other) && o > -25f) return BondType.Familia;
        return o > 60f ? BondType.AmigoCercano : o > 25f ? BondType.Amigo : o > 0f ? BondType.Conocido
            : o > -25f ? BondType.Neutral : o > -60f ? BondType.Rival : BondType.Enemigo;
    }

    public Unit RevengeTarget(IEnumerable<Unit> foes) => foes
        .Where(u => Vector3.Distance(u.transform.position, transform.position) < 15f && OpinionOf(u) <= -40f)
        .OrderBy(u => OpinionOf(u))
        .FirstOrDefault();

    bool Adult => !HasParents || AliveSeconds > 240f;

    void SetRomance(Unit other, Romance stage)
    {
        Lover = stage == Romance.Soltero ? null : other;
        Stage = stage;
        stageSince = Time.time;
    }

    void BreakUp(string reason)
    {
        Unit ex = Lover;
        if (ex == null) return;
        bool married = Stage == Romance.Casados;
        SetRomance(null, Romance.Soltero);
        ex.SetRomance(null, Romance.Soltero);
        Remember(ex, MemoryKind.Ruptura);
        ex.Remember(this, MemoryKind.Ruptura);
        Think("Rompí con " + ex.unitName, -12f);
        ex.Think(unitName + " me dejó", -22f);
        if (married) Family.CreateSingle(society, this); // salir de la familia deshace la pareja
        PlayerTools.Log($"{unitName} y {ex.unitName} {(married ? "se divorciaron" : "terminaron")} ({reason})");
    }

    void Flirt(Unit o)
    {
        if (Lover != null && !Is(Personality.Coqueto)) return;
        if (Lover != null && (Is(Personality.Leal) || Random.value > .3f)) return;
        bool accepts = o.OpinionOf(this) + o.Chemistry(this) > 10f && (o.Lover == null || o.Is(Personality.Coqueto));
        if (!accepts)
        {
            Think(o.unitName + " me rechazó", -10f);
            Remember(o, MemoryKind.Rechazo);
            return;
        }
        Remember(o, MemoryKind.Cita);
        o.Remember(this, MemoryKind.Cita);
        if (Lover == null && o.Lover == null)
        {
            SetRomance(o, Romance.Novios);
            o.SetRomance(this, Romance.Novios);
            Think("Estoy saliendo con " + o.unitName, 15f);
            o.Think("Estoy saliendo con " + unitName, 15f);
            return;
        }
        // Infidelidad: si la pareja está cerca, los descubre.
        foreach (Unit cheater in new[] { this, o })
        {
            Unit partner = cheater.Lover, third = cheater == this ? o : this;
            if (partner == null || partner == third || Vector3.Distance(partner.transform.position, transform.position) > 18f) continue;
            partner.Remember(cheater, MemoryKind.Infidelidad);
            partner.Remember(third, MemoryKind.Celos);
            partner.Think(cheater.unitName + " me fue infiel", -25f, 600f);
            PlayerTools.Log(partner.unitName + " descubrió la infidelidad de " + cheater.unitName);
            if (Random.value < (partner.Is(Personality.Celoso) ? .9f : .5f)) partner.BreakUp("infidelidad");
            if (partner.Is(Personality.Celoso)) partner.Brawl(third);
        }
    }

    // Pelea a puñetazos: deja golpes, nunca mata.
    public void Brawl(Unit o)
    {
        if (o == null || Vector3.Distance(o.transform.position, transform.position) > 20f) return;
        foreach (Unit fighter in new[] { this, o })
        {
            int part = Random.value < .5f ? 0 : Random.Range(2, 4);
            if (fighter.PartHp(part) > fighter.EffectivePartMaxHp(part) * .6f)
                fighter.DamagePart(part, fighter.EffectivePartMaxHp(part) * .1f);
            fighter.bruises[part]++;
            fighter.attackAnimTimer = .25f;
            fighter.Think("Me peleé a golpes", -6f);
            HitFx.Burst(fighter.Middle, new Color(1f, .85f, .3f), 10, 3f);
        }
        Remember(o, MemoryKind.Pelea);
        o.Remember(this, MemoryKind.Pelea);
        PlayerTools.Log(unitName + " y " + o.unitName + " se agarraron a golpes");
    }

    void Insult(Unit o)
    {
        o.Remember(this, MemoryKind.Insulto);
        o.Think(unitName + " me insultó", -4f, 120f);
        // La familia del ofendido también guarda rencor.
        if (o.family != null)
            foreach (Unit relative in o.family.members.ToList())
                if (relative != null && relative != o) relative.Remember(this, MemoryKind.RencorFamiliar);
        if (o.OpinionOf(this) < -30f && Random.value < (o.Is(Personality.Abrasivo) ? .5f : .25f)) o.Brawl(this);
    }

    void TickRomance()
    {
        if (!ReferenceEquals(Lover, null) && Lover == null) // murió
        {
            Think("Perdí a mi pareja", -30f, 900f);
            SetRomance(null, Romance.Soltero);
        }
        if (Partner != null && Lover != Partner) { SetRomance(Partner, Romance.Casados); Partner.SetRomance(this, Romance.Casados); }
        if (Lover == null) return;
        if (Lover.society != society) { BreakUp("la distancia"); return; }

        float opinion = OpinionOf(Lover), time = Time.time - stageSince;
        if (opinion < -10f && Random.value < .15f) { BreakUp("ya no se soportan"); return; }
        if (Stage == Romance.Novios && time > 90f && opinion > 30f)
        {
            Unit other = Lover;
            SetRomance(other, Romance.Comprometidos);
            other.SetRomance(this, Romance.Comprometidos);
            Think("Me comprometí", 15f);
            other.Think("Me comprometí", 15f);
        }
        else if (Stage == Romance.Comprometidos && time > 60f && society.enemies.Count == 0 && !DayNight.Night)
        {
            Unit spouse = Lover;
            // Cada uno deja su hogar anterior para fundar uno nuevo.
            Family.CreateSingle(society, this);
            Family.CreateSingle(society, spouse);
            Family.FormPair(society, this, spouse);
            SetRomance(spouse, Romance.Casados);
            spouse.SetRomance(this, Romance.Casados);
            Think("¡Me casé!", 25f, 600f);
            spouse.Think("¡Me casé!", 25f, 600f);
            foreach (Unit guest in society.members)
                if (guest != this && guest != spouse && guest.OpinionOf(this) > 10f) guest.Think("Fui a una boda", 8f);
            HitFx.Burst(Middle + Vector3.up, Color.white, 40, 4f);
            PlayerTools.Log($"¡{unitName} y {spouse.unitName} se casaron!");
        }
    }

    public void SocialTick()
    {
        foreach (Unit dead in memories.Keys.Where(k => k == null).ToList()) memories.Remove(dead);
        thoughts.RemoveAll(t => Time.time > t.until);
        if (society == null) return;
        TickRomance();
        if (IsSleeping) return;

        float mood = 0f;
        bool talked = false;
        foreach (Unit o in All.ToArray())
        {
            if (o == null || o == this || o.society != society || o.IsSleeping
                || (o.transform.position - transform.position).sqrMagnitude > 49f) continue;
            float opinion = OpinionOf(o);
            if (opinion > 25f) mood = Mathf.Max(mood, .1f);
            else if (opinion < -25f) mood -= .2f;
            if (talked || Random.value > .25f) continue;
            talked = true;

            if (society.enemies.Count > 0)
            {
                if (role == Role.Guerrero && o.role == Role.Guerrero) Remember(o, MemoryKind.LuchaJuntos);
                continue;
            }

            float quarrel = .1f + (opinion < 0f ? .2f : 0f) + (Happiness < 50f ? .15f : 0f)
                + (Is(Personality.Abrasivo) ? .2f : 0f) - (Is(Personality.Amable) ? .08f : 0f) - Chemistry(o) * .004f;
            bool couple = Lover == o;
            bool canCourt = Adult && o.Adult && !IsBloodKin(o) && !couple && Chemistry(o) > 0 && opinion >= 0f;

            if (Random.value < quarrel) Insult(o);
            else if (canCourt && Random.value < (Is(Personality.Coqueto) ? .5f : .2f)) Flirt(o);
            else
            {
                MemoryKind kind = couple ? MemoryKind.Cita
                    : HumanityStatus.StartsWith("Comiendo") ? MemoryKind.ComidaCompartida : MemoryKind.Charla;
                Remember(o, kind);
                if (Random.value < .8f) o.Remember(this, kind);
            }

            // Envidia por el oro o la casa del otro.
            if (family != null && o.family != null && o.family != family && Random.value < (Is(Personality.Envidioso) ? .3f : .05f)
                && (o.family.gold > family.gold * 2f + 50f || (family.home == null && o.family.home != null)))
                Remember(o, MemoryKind.Envidia);
        }
        if (mood != 0f) ChangeHappiness(mood);
    }

    public void DrawSocial(Rect area)
    {
        float y = area.y;
        void Line(string text, Color color)
        {
            if (y > area.yMax - 20f) return;
            GUI.color = color;
            GUI.Label(new Rect(area.x, y, area.width, 20f), text);
            y += 19f;
        }

        Line($"{unitName} · {string.Join(", ", Personalities)} · {Stage}" + (Lover != null ? " con " + Lover.unitName : ""), Color.white);
        Line("Pensamientos:", Color.yellow);
        foreach (var t in thoughts.OrderByDescending(t => t.until).Take(6))
            Line($"  {t.text} ({t.value:+0;-0})", t.value >= 0f ? Color.green : new Color(1f, .5f, .5f));
        Line("Relaciones:", Color.yellow);
        foreach (Unit o in memories.Keys.Concat(family != null ? family.members : Enumerable.Empty<Unit>())
            .Where(u => u != null && u != this).Distinct().OrderByDescending(u => Mathf.Abs(OpinionOf(u))).ToList())
        {
            float opinion = OpinionOf(o);
            string reason = memories.TryGetValue(o, out List<SocialMemory> list) && list.Count > 0
                ? list[list.Count - 1].kind.ToString() : "parentesco";
            Line($"  {o.unitName} [{BondWith(o)}] {opinion:+0;-0;0} | opina {o.OpinionOf(this):+0;-0;0} | {reason}",
                opinion > 0f ? Color.green : opinion < 0f ? new Color(1f, .5f, .5f) : Color.white);
        }
        GUI.color = Color.white;
    }
}

// Se crea solo al dar Play.
public class SocialSystem : MonoBehaviour
{
    readonly HashSet<Unit> registered = new HashSet<Unit>();
    float next;

    [RuntimeInitializeOnLoadMethod]
    static void Boot() => new GameObject("Social").AddComponent<SocialSystem>();

    void Update()
    {
        if (Time.time < next) return;
        next = Time.time + 2f;

        foreach (Unit unit in Unit.All.ToArray())
        {
            if (unit == null) continue;
            if (registered.Add(unit) && unit.HasParents)
                foreach (Unit parent in new[] { unit.ParentA, unit.ParentB })
                    if (parent != null)
                    {
                        parent.Remember(unit, MemoryKind.NacioHijo);
                        parent.Think("Nació mi hijo " + unit.unitName, 12f, 600f);
                    }
            unit.SocialTick();
        }

        foreach (Hospital hospital in Hospital.All)
            foreach (Unit patient in hospital.patients)
                if (patient != null)
                    foreach (Unit doctor in hospital.doctors) patient.Remember(doctor, MemoryKind.SalvoMiVida);
    }

    public static void OnKill(Unit killer, Unit victim)
    {
        Faith.OnDeath(victim);
        if (victim.society == null) return;
        var heirs = new List<Unit>();
        foreach (Unit unit in Unit.All.ToArray())
        {
            if (unit == null || unit == victim || unit.society != victim.society) continue;
            if (unit.IsRelative(victim)) heirs.Add(unit);
            if (unit.IsRelative(victim) || unit.OpinionOf(victim) > 25f)
            {
                unit.Remember(killer, MemoryKind.MataronSerQuerido);
                unit.Think("Mataron a " + victim.unitName, -15f, 600f);
            }
            else if (Vector3.Distance(unit.transform.position, victim.transform.position) < 10f)
                unit.Remember(killer, MemoryKind.VioMorir);
        }
        // Disputa por la herencia entre dos familiares.
        if (heirs.Count >= 2 && victim.family != null && victim.family.gold > 50f && Random.value < .5f)
        {
            heirs[0].Remember(heirs[1], MemoryKind.Herencia);
            heirs[1].Remember(heirs[0], MemoryKind.Herencia);
        }
    }
}