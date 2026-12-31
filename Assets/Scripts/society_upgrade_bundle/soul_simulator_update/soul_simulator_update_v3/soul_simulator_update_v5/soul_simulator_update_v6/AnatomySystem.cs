using System.Collections.Generic;
using System.Linq;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Anatomía, heridas, ánimo y partículas. Se crea solo al dar Play.
public class AnatomySystem : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod]
    static void Boot() => new GameObject("Anatomia").AddComponent<AnatomySystem>();

    void Update()
    {
        if (Time.deltaTime <= 0f) return;
        foreach (Unit unit in Unit.All.ToArray())
            if (unit != null) unit.AnatomyTick(Time.deltaTime);
    }
}

public static class HitFx
{
    static ParticleSystem fx;

    public static void Burst(Vector3 position, Color color, int count, float speed)
    {
        if (!fx)
        {
            var go = new GameObject("Particulas");
            fx = go.AddComponent<ParticleSystem>();
            var main = fx.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1.5f;
            main.maxParticles = 5000;
            var emission = fx.emission;
            emission.enabled = false;
            var shape = fx.shape;
            shape.enabled = false;
            go.GetComponent<ParticleSystemRenderer>().material = new Material(Shader.Find("Sprites/Default"));
            fx.Play();
        }
        for (int i = 0; i < count; i++)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = (Random.insideUnitSphere + Vector3.up) * speed,
                startColor = color,
                startSize = Random.Range(.15f, .4f),
                startLifetime = .8f
            };
            fx.Emit(p, 1);
        }
    }
    public static void ShowMissText(Vector3 position)
    {
        GameObject go = new GameObject("FalloText");
        go.transform.position = position + Vector3.up * 2.5f;

        TextMesh tm = go.AddComponent<TextMesh>();
        tm.text = "Fallo";
        tm.fontSize = 35;
        tm.color = Color.red;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;

        go.AddComponent<FloatingText>();
    }
}
public class FloatingText : MonoBehaviour
{
    public float duration = 1f;
    float elapsed;

    void Update()
    {
        elapsed += Time.deltaTime;
        transform.position += Vector3.up * Time.deltaTime * 1.5f; // Flota hacia arriba

        // Desvanecimiento opcional
        TextMesh tm = GetComponent<TextMesh>();
        if (tm != null) tm.color = new Color(1f, 0f, 0f, 1f - (elapsed / duration));

        if (elapsed >= duration) Destroy(gameObject);
    }
}
public static class AnatomyHud
{

    static readonly Rect[] Boxes =
    {
        new Rect(85, 28, 60, 40), new Rect(85, 72, 60, 90), new Rect(12, 72, 68, 70),
        new Rect(150, 72, 68, 70), new Rect(48, 168, 66, 70), new Rect(116, 168, 66, 70)
    };

    public static void Draw(Unit unit, Rect area)
    {
        GUI.Box(area, "Anatomía");
        Color old = GUI.backgroundColor;
        string[] woundLabels = { "", "Corte leve", "Corte medio", "Corte grave", "Amputación" };

        for (int i = 0; i < 6; i++)
        {
            Rect r = Boxes[i];
            r.position += area.position;

            // Color base
            Color baseColor = unit.lostPart[i] ? Color.black :
                Color.Lerp(Color.red, Color.green, unit.PartHp(i) / unit.EffectivePartMaxHp(i));

            // Texto detallado
            string details = Unit.PartNames[i] + "\n";
            details += unit.lostPart[i] ? "INÚTIL\n" : $"{unit.PartHp(i):0}/{unit.EffectivePartMaxHp(i):0}\n";

            // Heridas activas en esta parte
            int bleedingHere = 0;
            int worstSeverity = 0;
            foreach (var w in unit.GetWoundsOnPart(i))
            {
                if (w.bleeding) bleedingHere++;
                if (w.severity > worstSeverity) worstSeverity = w.severity;
            }

            if (worstSeverity > 0)
                details += woundLabels[Mathf.Min(worstSeverity, 4)] + "\n";
            if (bleedingHere > 0)
                details += $"Sangrando x{bleedingHere}\n";
            if (unit.scarCountOnPart(i) > 0)
                details += $"Cicatrices: {unit.scarCountOnPart(i)}\n";
            if (unit.bruiseCountOnPart(i) > 0)
                details += $"Moretones: {unit.bruiseCountOnPart(i)}";

            GUI.backgroundColor = baseColor;
            GUI.Box(r, details);
        }
        GUI.backgroundColor = old;
        GUI.Label(new Rect(area.x + 8, area.y + 242, area.width - 16, 56), unit.WoundSummary);
    }
}

public partial class Unit
{
    public static readonly string[] PartNames = { "Cabeza", "Torso", "Brazo izq.", "Brazo der.", "Pierna izq.", "Pierna der." };
    static readonly int[] PartChild = { 1, 0, 2, 3, 4, 5 }; // orden de los cubos en Create
    static readonly float[] CutChance = { 0f, .2f, .35f, .55f, .75f };

    // ✅ DESPUÉS
    public class Wound { public int severity; public bool bleeding; public float until; public int part; }

    public readonly bool[] lostPart = new bool[6];
    readonly List<Wound> wounds = new List<Wound>();

    public bool HasActiveWounds() => wounds.Count > 0;
    bool headTrauma;
    public int scarCountOnPart(int part) => scars[part];
    public int bruiseCountOnPart(int part) => bruises[part];

    public List<Wound> GetWoundsOnPart(int part)
    {
        // Necesitas guardar la parte en cada Wound. Modifica la clase Wound:
        return wounds.Where(w => w.part == part).ToList();
    }
    float incapacitatedUntil, nextBleedTick;
    int reaction, lastPart; // reaction: 0 sin decidir, 1 pelea a muerte, 2 huye

    public bool PickingBerries => productionSite == null && node != null && node.kind == Kind.Bayas;

    // Sanguinario: cada herida sangrante suma daño según su gravedad (1, 3 o 5).
    public float BloodFury
    {
        get
        {
            float severity = 0f;
            foreach (Wound w in wounds) if (w.bleeding) severity += w.severity;
            return Has(Trait.Sanguinario) ? 1f + WorldManager.Balance.bloodFuryPerSeverity * severity : 1f;
        }
    }

    public bool Incapacitated => Time.time < incapacitatedUntil;
    public float LegFactor => Mathf.Lerp(.4f, 1f, Mathf.Min(health[4], health[5])) * Battlefield.SpeedAt(transform.position);
    public Color ArmorColor => weaponTier >= 3 ? new Color(.25f, .85f, 1f) : weaponTier == 2 ? new Color(.75f, .78f, .82f)
        : weaponTier == 1 ? new Color(.45f, .46f, .48f) : new Color(.5f, .33f, .18f);

    public string WoundSummary
    {
        get
        {
            int bleeding = wounds.FindAll(w => w.bleeding).Count;
            string armor = !armored ? "sin armadura" : new[] { "de cuero", "de piedra", "de hierro", "de diamante" }[weaponTier];
            string state = Incapacitated ? $"Huyendo {incapacitatedUntil - Time.time:0} s" : reaction == 1 ? "Pelea hasta la muerte" : "En pie";
            if (BloodFury > 1f) state += $" (+{(BloodFury - 1f) * 100f:0}%)";
            return $"{state} · sangre {BloodPercent:0}% · dolor {PainPercent:0}%\nHeridas {wounds.Count} (sangrando {bleeding})\nArmadura {armor}";
        }
    }

    // Devuelve el daño final y aplica golpe en la cabeza, cortes y amputaciones.
    public float ResolveHit(float damage, Unit attacker)
    {
        float field = FieldModifier(attacker);
        lastPart = 1;
        if (field <= 0f) return 0f;
        float final = ApplyHit(damage * (attacker != null ? attacker.BloodFury : 1f) * field, attacker);
        bool dangerous = health[lastPart] < .5f || hp < MaxHp * .5f;
        if (dangerous && role == Role.Guerrero && society != null && society.enemies.Count > 0) React();
        return final;
    }

    void React()
    {
        if (Has(Trait.Sanguinario)) reaction = 1;
        else if (reaction == 0) reaction = Random.value < WorldManager.Balance.fightToDeathChance ? 1 : 2;

        if (reaction == 2)
        {
            fleeingToHome = true;
            isSheltered = false;
        }

        // ✅ GUARD RESTAURADO (una sola vez)
        if (reaction != 2 || Incapacitated) return;

        incapacitatedUntil = Time.time + 30f;
        foreach (Wound w in wounds) incapacitatedUntil = Mathf.Max(incapacitatedUntil, w.until);

        // ⚠️ IMPORTANTE: NO hacemos enabled = false, porque eso detendría Update()
        // y la unidad nunca ejecutaría la lógica de fleeingToHome en Fight().
        // La huida a casa ya se gestiona desde Fight(); solo marcamos el temporizador.
    }

    float ApplyHit(float damage, Unit attacker)
    {
        SimulationBalance b = WorldManager.Balance;
        bool arrow = attacker != null && attacker.bow
            && (!attacker.sword || Vector3.Distance(attacker.transform.position, transform.position) > 5f);
        int part = 1;
        if (attacker != null)
        {
            float mastery = arrow ? attacker.BowMastery : attacker.SwordMastery;
            if (Random.value < b.headChance + b.headChancePerMastery * mastery) part = 0;
            else if (Random.value > .4f) part = Random.Range(2, 6);
            if (lostPart[part]) part = 1;
        }
        lastPart = part;

        float final = damage * (part == 0 ? 1.5f : 1f) * DamageTaken();

        // FIX: Lerdo se activa si el daño en la cabeza supera el 60% (HP < 40)
        if (part == 0 && health[0] < .4f) headTrauma = true;

        DamagePart(part, final);

        Vector3 at = transform.position + Vector3.up * (part == 0 ? 1.8f : part >= 4 ? .4f : 1.1f) * transform.localScale.y;

        // FIX: Sistema de contusiones (Blunt) ajustable por armadura y escudo
        bool blunt = attacker == null || (!attacker.sword && !arrow);
        if (!blunt)
        {
            float bluntThreshold = b.baseBluntChance;
            if (armored) bluntThreshold += b.armorBluntBonus;
            if (shield) bluntThreshold += b.shieldBluntBonus;
            if (Random.value < bluntThreshold) blunt = true;
        }

        if (blunt)
        {
            HitFx.Burst(at, new Color(1f, .85f, .3f), 10, 4f);
            return final;
        }
        HitFx.Burst(at, new Color(.7f, 0f, 0f), 22, 3.5f);

        int weapon = attacker.weaponTier, armorTier = armored ? weaponTier : -1;
        int difference = weapon - armorTier;

        // FIX: Chances de cortes y amputaciones según diferencia de tiers (ajustable en WorldManager)
        float cutChance;
        if (difference <= 0) cutChance = (weapon == 3 && armorTier == 3) ? b.equalTierCutChance : 0f;
        else if (difference == 1) cutChance = b.baseLightCutChance;
        else if (difference == 2) cutChance = b.baseNormalCutChance;
        else if (difference == 3) cutChance = b.baseHeavyCutChance;
        else cutChance = b.baseAmputationChance;

        int severity = difference <= 1 ? 1 : 3;

        if (Random.value < cutChance)
        {
            if ((part == 2 || part == 3) && !arrow) Amputate(part);
            else
            {
                AddWound(severity, part);
                // Cicatriz: 50% en grave, 25% en medio
                float scarChance = severity == 3 ? 0.5f : severity == 1 ? 0.25f : 0f;
                if (Random.value < scarChance)
                {
                    scars[part]++;
                    // Recalcula el tope de esa parte
                    // la cicatriz baja el tope de la parte
                }
            }
        }
        else if (cutChance > 0f && Random.value < b.secondaryWoundChance)
        {
            AddWound(severity, part);
        }

        // Moretones por golpes contundentes (50% chance)
        if (blunt && Random.value < 0.5f)
        {
            bruises[part]++;
        }
        return final;
    }

    void AddWound(int severity, int part)
    {
        float duration = severity == 1 ? 30f : severity == 3 ? 60f : 120f;
        wounds.Add(new Wound { severity = severity, bleeding = severity == 5 || Random.value < .5f, until = Time.time + duration, part = part });
        ChangeHappiness(-5f);
    }

    void Amputate(int part)
    {
        lostPart[part] = true;
        health[part] = 0f;
        transform.GetChild(PartChild[part]).GetComponent<Renderer>().enabled = false;
        GameObject limb = WorldManager.Part(null, PrimitiveType.Cube,
            transform.position + new Vector3(Random.Range(-1f, 1f), .15f, Random.Range(-1f, 1f)),
            new Vector3(.25f, .25f, .8f), new Color(.6f, .1f, .1f));
        Destroy(limb, 30f);
        HitFx.Burst(Middle, new Color(.6f, 0f, 0f), 60, 5f);

        // FIX: Solo da el trait Manco si es un brazo (2 = izq, 3 = der)
        if ((part == 2 || part == 3) && !Has(Trait.Manco)) ToggleTrait(Trait.Manco);
        AddWound(5, part);
    }

    public void AnatomyTick(float dt)
    {
        if (AliveSeconds > 1000f && !Has(Trait.Sabio)) ToggleTrait(Trait.Sabio);
        SimulationBalance b = WorldManager.Balance;
        ChangeHappiness(-b.moodDecayPerSecond * dt);
        // Muerte instantánea si el torso llega a 0
        for (int i = 2; i < 6; i++)
            if (!lostPart[i] && health[i] <= 0f) // queda inútil aunque no se haya amputado
            {
                lostPart[i] = true;
                if (i < 4 && !Has(Trait.Manco)) ToggleTrait(Trait.Manco);
            }
        if (Dead)
        {
            Die();
            return;
        }
        bool tick = Time.time >= nextBleedTick;
        if (tick) nextBleedTick = Time.time + b.bleedMoodTick;
        for (int i = wounds.Count - 1; i >= 0; i--)
        {
            Wound w = wounds[i];
            if (Time.time >= w.until) { wounds.RemoveAt(i); continue; }
            if (!w.bleeding) continue;
            hp -= b.bleedDamagePerSecond * w.severity * dt * MaxHp / 100f;
            if (!tick) continue;
            ChangeHappiness(-5f);
            HitFx.Burst(Middle, new Color(.6f, 0f, 0f), 4, 1f);
        }
        if (hp <= 0f) { Die(); return; }

        if (!enabled)
        {
            if (!Incapacitated) enabled = true;
            else if (society != null)
                transform.position = Vector3.MoveTowards(transform.position, society.center, 4f * LegFactor * dt);
        }

        if (society != null && society.enemies.Count > 0) return;
        reaction = 0;
        if (headTrauma)
        {
            headTrauma = false;
            if (!Has(Trait.Lerdo)) ToggleTrait(Trait.Lerdo);
        }
        for (int i = 0; i < 6; i++)
            if (!lostPart[i]) health[i] = Mathf.Min(1f, health[i] + dt / 100f);
        blood = Mathf.Min(1f, blood + dt / 100f);
    }
}