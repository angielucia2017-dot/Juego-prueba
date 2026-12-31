using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum Season { Primavera, Verano, Otono, Invierno }

// Zonas tácticas: 0 colina, 1 bosque, 2 pantano. Río en x=0 con 3 puentes.
public static class Battlefield
{
    public static readonly (Vector3 center, float radius, int kind)[] Zones =
    {
        (new Vector3(-35, 0, 55), 34f, 0), (new Vector3(35, 0, -55), 34f, 0),
        (new Vector3(40, 0, 55), 42f, 1), (new Vector3(-40, 0, -55), 42f, 1),
        (new Vector3(100, 0, 75), 34f, 2), (new Vector3(-100, 0, -75), 34f, 2)
    };
    public static readonly float[] Bridges = { -80f, 0f, 80f };

    public static bool In(Vector3 p, int kind) => Zones.Any(z => z.kind == kind && Vector3.Distance(z.center, p) < z.radius);
    public static bool IsRiver(Vector3 p, float margin) => Mathf.Abs(p.x) < 4f + margin;

    public static float SpeedAt(Vector3 p)
    {
        float speed = 1f;
        // El río frena salvo en los puentes o congelado en invierno.
        if (IsRiver(p, 0f) && Climate.Season != Season.Invierno && !Bridges.Any(z => Mathf.Abs(p.z - z) < 5f)) speed *= .4f;
        if (In(p, 2)) speed *= .6f;
        if (In(p, 1)) speed *= .85f;
        if (Climate.Raining) speed *= .8f;
        return speed;
    }
}

public class Climate : MonoBehaviour
{
    public static bool Raining { get; private set; }
    static int Day => Mathf.FloorToInt((8f + Time.time / DayNight.SecondsPerGameHour) / 24f);
    public static Season Season => (Season)(Day / 2 % 4); // cada estación dura 2 días
    public static bool Drought => Season == Season.Verano && !Raining;
    public static float FoodFactor => Season == Season.Invierno ? .5f : Season == Season.Verano ? 1.3f : 1f;

    readonly List<(StructureHealth target, float until)> fires = new List<(StructureHealth, float)>();
    int lastDay = -1;
    float next;
    LineRenderer river;

    [RuntimeInitializeOnLoadMethod]
    static void Boot() => new GameObject("Clima").AddComponent<Climate>();

    void Start()
    {
        Color[] ground = { new Color(.55f, .65f, .3f), new Color(.2f, .4f, .2f), new Color(.3f, .32f, .2f) };
        foreach (var z in Battlefield.Zones)
        {
            var root = new GameObject("Zona").transform;
            root.position = z.center;
            WorldManager.Part(root, PrimitiveType.Cylinder, Vector3.up * .03f, new Vector3(z.radius * 2f, .03f, z.radius * 2f), ground[z.kind]);
            for (int i = 0; i < 9 && z.kind < 2; i++)
            {
                Vector2 o = Random.insideUnitCircle * z.radius * .8f;
                if (z.kind == 1) WorldManager.Part(root, PrimitiveType.Cube, new Vector3(o.x, 2f, o.y), new Vector3(1.2f, 4f, 1.2f), ground[1] * .7f);
                else WorldManager.Part(root, PrimitiveType.Sphere, new Vector3(o.x, 0f, o.y), new Vector3(5f, 1.5f, 5f), ground[0] * .85f);
            }
        }
        river = WorldManager.Line(Color.blue, 8f);
        river.SetPosition(0, new Vector3(0f, .08f, -190f));
        river.SetPosition(1, new Vector3(0f, .08f, 190f));
        foreach (float z in Battlefield.Bridges)
            WorldManager.Part(null, PrimitiveType.Cube, new Vector3(0f, .15f, z), new Vector3(11f, .2f, 9f), new Color(.45f, .3f, .15f));
    }

    void Update()
    {
        river.startColor = river.endColor = Season == Season.Invierno ? new Color(.8f, .93f, 1f) : new Color(.15f, .45f, .8f);
        if (Raining || Season == Season.Invierno)
            for (int i = 0; i < 2; i++)
            {
                Vector2 p = Random.insideUnitCircle * 120f;
                HitFx.Burst(new Vector3(p.x, 18f, p.y), Raining ? new Color(.5f, .7f, 1f) : Color.white, 1, .3f);
            }
        if (Time.time < next) return;
        next = Time.time + 2f;

        if (Day != lastDay)
        {
            lastDay = Day;
            Raining = Season != Season.Invierno && Random.value < (Season == Season.Verano ? .1f : .4f);
            PlayerTools.Log($"Día {Day + 1}: {Season}" + (Raining ? ", con lluvia" : ""));
        }

        // Incendios en sequía; la lluvia los apaga.
        if (Drought && Random.value < .03f)
        {
            var burnable = FindObjectsOfType<StructureHealth>();
            if (burnable.Length > 0) fires.Add((burnable[Random.Range(0, burnable.Length)], Time.time + 30f));
        }
        fires.RemoveAll(f => f.target == null || Raining || Time.time > f.until);
        foreach (var f in fires.ToList())
        {
            HitFx.Burst(f.target.transform.position + Vector3.up * 2f, new Color(1f, .4f, 0f), 25, 2f);
            f.target.TakeDamage(20f, null);
        }

        foreach (Unit unit in Unit.All.ToArray()) unit.DiseaseTick();
    }

    void OnGUI() => GUI.Box(new Rect(Screen.width / 2f - 90f, 70f, 180f, 24f),
        $"Día {Day + 1} · {Season}" + (Raining ? " · Lluvia" : Drought ? " · Sequía" : ""));
}

public partial class Unit
{
    float sickUntil;

    public void DiseaseTick()
    {
        float risk = (Season.Invierno == Climate.Season ? .004f : 0f) + (Battlefield.In(transform.position, 2) ? .03f : 0f);
        if (Time.time >= sickUntil && Random.value < risk) sickUntil = Time.time + 60f;
        if (Time.time >= sickUntil) return;
        hp -= MaxHp / 100f;
        ChangeHappiness(-1f);
        if (hp <= 0f) Die();
    }

    // Terreno, lluvia y fe sobre un golpe recibido. 0 = falla.
    public float FieldModifier(Unit attacker)
    {
        if (attacker == null) return 1f;
        bool arrow = attacker.bow && (!attacker.sword || Vector3.Distance(attacker.transform.position, transform.position) > 5f);
        bool cover = Battlefield.In(transform.position, 1);
        float miss = (cover ? .25f : 0f) + (arrow && Climate.Raining ? .2f : 0f);
        if (Random.value < miss) { HitFx.ShowMissText(transform.position); return 0f; }
        float bonus = 1f;
        if (arrow && Battlefield.In(attacker.transform.position, 0)) bonus *= 1.3f;
        if (!cover && Battlefield.In(attacker.transform.position, 1)) bonus *= 1.2f; // emboscada
        return bonus * Faith.DamageBuff(attacker.society);
    }
}