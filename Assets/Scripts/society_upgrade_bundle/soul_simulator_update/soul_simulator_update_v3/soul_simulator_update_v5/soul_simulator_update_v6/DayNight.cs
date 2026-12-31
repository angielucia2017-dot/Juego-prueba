using UnityEngine;

// El reloj empieza a las 08:00; la duración de cada hora se configura en SimulationBalance.
public class DayNight : MonoBehaviour
{
    public static float SecondsPerGameHour => WorldManager.Balance.secondsPerGameHour;

    public static float Hour => (8f + Time.time / SecondsPerGameHour) % 24f;
    public static bool Night => Hour >= 22f || Hour < 6f;
    public static float SecondsUntil(float hour) => ((hour - Hour + 24f) % 24f) * SecondsPerGameHour;
    public static string ClockText => (Night ? "NOCHE " : "DÍA ") +
        $"{Mathf.FloorToInt(Hour):00}:{Mathf.FloorToInt((Hour % 1f) * 60f):00}";

    static bool populated;
    Light sun;

    void Start()
    {
        sun = FindObjectOfType<Light>();
        PopulateWorld(false);
    }

    // WorldManager llama a esta versión forzada después de limpiar las listas
    // estáticas; así no importa el orden de ejecución de Start entre objetos.
    public void PopulateWorld(bool force)
    {
        if (populated && !force) return;
        populated = true;

        Scatter(Kind.Vaca, 25);
        Scatter(Kind.Cerdo, 25);
        Scatter(Kind.Pez, 10);
        Scatter(Kind.Piedra, 25);
        Scatter(Kind.Hierro, 15);
        Scatter(Kind.Diamante, 7);
        Scatter(Kind.Arbol, 55);
        Scatter(Kind.Bayas, 45);
    }

    static void Scatter(Kind kind, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 random = Random.insideUnitCircle * 150f;
            ResourceNode.Create(new Vector3(random.x, 0f, random.y), kind);
        }
    }

    void Update()
    {
        float targetIntensity = Night ? .2f : 1f;
        if (sun) sun.intensity = Mathf.MoveTowards(sun.intensity, targetIntensity, Time.deltaTime);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        Color targetAmbient = Night ? new Color(.1f, .1f, .25f) : new Color(.55f, .55f, .55f);
        RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, targetAmbient, Time.deltaTime);
    }
}
