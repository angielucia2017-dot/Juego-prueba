using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum MemoryKind
{
    Charla, Insulto, ComidaCompartida, LuchaJuntos, SalvoMiVida, MataronSerQuerido, VioMorir, NacioHijo,
    Cita, Rechazo, Ruptura, Infidelidad, Celos, Pelea, Envidia, Herencia, RencorFamiliar, Boda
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
        (12f, 600f, 4), (-15f, 600f, 2), (-35f, 1500f, 1), (-60f, 2400f, 1), (-25f, 900f, 2), (-25f, 900f, 3), (-6f, 600f, 3), (-20f, 1800f, 1), (-8f, 900f, 3), (18f, 2400f, 3)
    };

    public readonly Dictionary<Unit, List<SocialMemory>> memories = new Dictionary<Unit, List<SocialMemory>>();
    public readonly Dictionary<Unit, List<SocialHistoryEntry>> socialHistory = new Dictionary<Unit, List<SocialHistoryEntry>>();
    Unit selectedSocialPerson;
    Vector2 socialHistoryScroll;

    public sealed class SocialHistoryEntry
    {
        public MemoryKind kind;
        public float time;
        public string description;
    }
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
        if (!socialHistory.TryGetValue(other, out List<SocialHistoryEntry> history))
            socialHistory[other] = history = new List<SocialHistoryEntry>();
        history.Add(new SocialHistoryEntry { kind = kind, time = Time.time, description = HistoryText(kind, other) });
        if (history.Count > 120) history.RemoveAt(0);
        SocialSystem.ShowSpeech(this, SpeechText(kind));
    }

    string HistoryText(MemoryKind kind, Unit other)
    {
        switch (kind)
        {
            case MemoryKind.Charla: return "Conversaron";
            case MemoryKind.Insulto: return other.unitName + " le insultó";
            case MemoryKind.ComidaCompartida: return "Compartieron comida";
            case MemoryKind.LuchaJuntos: return "Lucharon juntos";
            case MemoryKind.SalvoMiVida: return other.unitName + " le salvó la vida";
            case MemoryKind.MataronSerQuerido: return "Mataron a alguien querido";
            case MemoryKind.VioMorir: return "Presenció una muerte";
            case MemoryKind.NacioHijo: return "Nació su hijo/a";
            case MemoryKind.Cita: return "Tuvieron una cita o momento romántico";
            case MemoryKind.Rechazo: return "Fue rechazado/a";
            case MemoryKind.Ruptura: return "Terminaron su relación";
            case MemoryKind.Infidelidad: return "Hubo una infidelidad";
            case MemoryKind.Celos: return "Sintió celos";
            case MemoryKind.Pelea: return "Se pelearon";
            case MemoryKind.Envidia: return "Sintió envidia";
            case MemoryKind.Herencia: return "Disputa por una herencia";
            case MemoryKind.RencorFamiliar: return "Surgió rencor familiar";
            case MemoryKind.Boda: return "Asistieron a una boda";
            default: return kind.ToString();
        }
    }

    string SpeechText(MemoryKind kind)
    {
        switch (kind)
        {
            case MemoryKind.Charla: return Random.value < .5f ? "¡Hola! ¿Cómo estás?" : "Qué buen día, ¿no?";
            case MemoryKind.ComidaCompartida: return "¿Quieres compartir esto?";
            case MemoryKind.Cita: return Random.value < .5f ? "Me encanta pasar tiempo contigo" : "¿Salimos a pasear?";
            case MemoryKind.Insulto: return "¡Eso no me gustó!";
            case MemoryKind.Rechazo: return "Creo que no estamos en la misma sintonía...";
            case MemoryKind.Pelea: return "¡No vuelvas a hacerlo!";
            case MemoryKind.LuchaJuntos: return "¡Cubramos ese flanco!";
            case MemoryKind.Celos: return "¿Qué está pasando entre ustedes?";
            case MemoryKind.Boda: return "¡Que vivan los novios!";
            default: return kind == MemoryKind.Envidia ? "Ojalá tuviera eso..." : "";
        }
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
            SocialSystem.ShowSpeech(this, "¿Te gustaría salir conmigo?");
            SocialSystem.ShowSpeech(o, "Lo siento, no siento lo mismo.");
            Remember(o, MemoryKind.Rechazo);
            return;
        }
        Remember(o, MemoryKind.Cita);
        o.Remember(this, MemoryKind.Cita);
        if (Lover == null && o.Lover == null)
        {
            SetRomance(o, Romance.Novios);
            o.SetRomance(this, Romance.Novios);
            SocialSystem.ShowSpeech(this, "¿Quieres ser mi pareja?");
            SocialSystem.ShowSpeech(o, "¡Sí, me encantaría!");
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
            if (Random.value < (partner.Is(Personality.Celoso)
                ? WorldManager.Balance.jealousBreakupChanceOnInfidelity
                : WorldManager.Balance.breakupChanceOnInfidelity)) partner.BreakUp("infidelidad");
            if (partner.Is(Personality.Celoso)
                && Random.value < WorldManager.Balance.jealousBrawlChance) partner.Brawl(third);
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
        SimulationBalance balance = WorldManager.Balance;
        float brawlChance = balance.brawlAfterInsultChance
            * (o.Is(Personality.Abrasivo) ? balance.abrasiveBrawlMultiplier : 1f);
        if (o.OpinionOf(this) < -30f && Random.value < Mathf.Clamp01(brawlChance)) o.Brawl(this);
    }

    bool spouseHomeMissing(Unit other) => other == null || other.family == null || other.family.home == null;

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
        if (opinion < -10f && Random.value < WorldManager.Balance.breakupChanceWhenOpinionLow)
        { BreakUp("ya no se soportan"); return; }
        if (Stage == Romance.Novios && time > 180f && opinion > 30f)
        {
            Unit other = Lover;
            SetRomance(other, Romance.Comprometidos);
            other.SetRomance(this, Romance.Comprometidos);
            Think("Me comprometí", 15f);
            other.Think("Me comprometí", 15f);
        }
        else if (Stage == Romance.Comprometidos && time > 120f && society.enemies.Count == 0 && !DayNight.Night)
        {
            if (family == null || family.home == null || spouseHomeMissing(Lover)) return;
            Unit spouse = Lover;
            // La pareja debe tener vivienda antes de celebrar el matrimonio.
            Family.FormPair(society, this, spouse);
            SetRomance(spouse, Romance.Casados);
            spouse.SetRomance(this, Romance.Casados);
            Think("¡Me casé!", 25f, 600f);
            spouse.Think("¡Me casé!", 25f, 600f);
            Remember(spouse, MemoryKind.Boda);
            spouse.Remember(this, MemoryKind.Boda);
            Vector3 weddingVenue = family != null && family.home != null
                ? family.home.transform.position : transform.position;
            foreach (Unit guest in society.members)
                if (guest != this && guest != spouse && (guest.OpinionOf(this) > 10f || guest.IsRelative(this)))
                {
                    guest.BeginSocialVisit(weddingVenue, 22f);
                    guest.Think("Asistí a la boda de " + unitName, 8f, 900f);
                    guest.Remember(this, MemoryKind.Boda);
                    SocialSystem.ShowSpeech(guest, "¡Vivan los novios!");
                }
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

            SimulationBalance balance = WorldManager.Balance;
            float quarrel = balance.socialQuarrelBaseChance
                + (opinion < 0f ? balance.quarrelNegativeOpinionBonus : 0f)
                + (Happiness < 50f ? balance.quarrelLowHappinessBonus : 0f)
                + (Is(Personality.Abrasivo) ? balance.quarrelAbrasiveBonus : 0f)
                - (Is(Personality.Amable) ? balance.quarrelKindnessReduction : 0f)
                - Chemistry(o) * .004f;
            quarrel = Mathf.Clamp01(quarrel);
            bool couple = Lover == o;
            bool canCourt = Adult && o.Adult && !IsBloodKin(o) && !couple && Chemistry(o) > 0 && opinion >= 0f;

            if (Random.value < quarrel) Insult(o);
            else if (canCourt && Random.value < (Is(Personality.Coqueto)
                ? WorldManager.Balance.flirtChanceWhenFlirty : WorldManager.Balance.flirtChance)) Flirt(o);
            else
            {
                MemoryKind kind = couple ? MemoryKind.Cita
                    : HumanityStatus.StartsWith("Comiendo") ? MemoryKind.ComidaCompartida : MemoryKind.Charla;
                Remember(o, kind);
                if (Random.value < .8f) o.Remember(this, kind);
                SocialSystem.TryStartWalk(this, o, couple || canCourt);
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
        GUI.Label(new Rect(area.x, area.y, area.width, 22f),
            $"{unitName} · {string.Join(", ", Personalities)} · {Stage}" + (Lover != null ? " con " + Lover.unitName : ""));
        float top = area.y + 26f;
        GUI.Label(new Rect(area.x, top, 190f, 20f), "RELACIONES (selecciona una)");
        GUI.Label(new Rect(area.x + 205f, top, area.width - 205f, 20f),
            selectedSocialPerson != null ? "HISTORIA CON " + selectedSocialPerson.unitName : "HISTORIAL DE RELACIÓN");
        var people = memories.Keys.Concat(socialHistory.Keys)
            .Concat(family != null ? family.members : Enumerable.Empty<Unit>())
            .Where(u => u != null && u != this).Distinct()
            .OrderByDescending(OpinionOf).ToList();
        float listY = top + 24f;
        for (int i = 0; i < Mathf.Min(people.Count, 18); i++)
        {
            Unit other = people[i];
            string label = (selectedSocialPerson == other ? "▶ " : "") + other.unitName + " · " + BondWith(other);
            if (GUI.Button(new Rect(area.x, listY + i * 25f, 194f, 23f), label))
            {
                selectedSocialPerson = other;
                socialHistoryScroll = Vector2.zero;
            }
        }
        Rect historyArea = new Rect(area.x + 205f, top + 24f, area.width - 205f, area.height - 52f);
        if (selectedSocialPerson == null)
        {
            GUI.Label(new Rect(historyArea.x + 8f, historyArea.y + 8f, historyArea.width - 16f, 60f),
                "Haz clic en una persona para descubrir su historia: conversaciones, conflictos, citas, celos y reconciliaciones.");
            return;
        }
        if (!socialHistory.TryGetValue(selectedSocialPerson, out List<SocialHistoryEntry> entries))
            entries = new List<SocialHistoryEntry>();
        var ordered = entries.OrderByDescending(e => e.time).ToList();
        float contentHeight = Mathf.Max(historyArea.height, ordered.Count * 39f + 40f);
        socialHistoryScroll = GUI.BeginScrollView(historyArea, socialHistoryScroll,
            new Rect(0f, 0f, historyArea.width - 18f, contentHeight));
        GUI.Label(new Rect(6f, 4f, historyArea.width - 24f, 22f),
            $"Opinión: {OpinionOf(selectedSocialPerson):+0;-0;0} · {BondWith(selectedSocialPerson)}");
        for (int i = 0; i < ordered.Count; i++)
        {
            SocialHistoryEntry entry = ordered[i];
            float yy = 30f + i * 39f;
            GUI.Label(new Rect(7f, yy, historyArea.width - 28f, 20f), entry.description);
            GUI.Label(new Rect(7f, yy + 18f, historyArea.width - 28f, 17f),
                "Hace " + Mathf.Max(0f, Time.time - entry.time).ToString("0") + " s · " + entry.kind);
        }
        if (ordered.Count == 0)
            GUI.Label(new Rect(7f, 34f, historyArea.width - 28f, 42f), "Todavía no hay acontecimientos registrados.");
        GUI.EndScrollView();
    }
}

// Se crea solo al dar Play.
public partial class SocialSystem : MonoBehaviour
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