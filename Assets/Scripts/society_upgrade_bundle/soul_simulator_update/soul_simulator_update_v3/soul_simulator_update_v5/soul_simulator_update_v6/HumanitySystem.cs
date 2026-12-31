using System.Linq;
using UnityEngine;

// Director global de necesidades, horarios y ocio. Añadir al GameObject de WorldManager.
public class HumanitySystem : MonoBehaviour
{
    public static HumanitySystem Instance { get; private set; }

    [Header("Jornada por gobierno (horas de juego)")]
    [Range(1f, 18f)] public float capitalistWorkHours = 12f;
    [Range(1f, 18f)] public float democraticWorkHours = 8f;
    [Range(1f, 18f)] public float socialistWorkHours = 6f;

    [Header("Comida y hambre")]
    [Min(0f)] public float hungerLossPerSecond = .42f;
    [Range(0f, 100f)] public float mealRequestThreshold = 65f;
    [Range(1f, 100f)] public float mealRestore = 38f;
    [Range(1, 5)] public int maximumPersonalMeals = 2;
    [Min(.2f)] public float eatingDurationSeconds = 2.5f;
    [Range(0f, 100f)] public float starvationThreshold = 12f;
    [Min(0f)] public float starvationDamagePerSecond = 1.5f;
    [Min(0f)] public float hungerHappinessLossPerSecond = .5f;
    [Min(0f)] public float minimumFoodForLeisure = 50f;

    [Header("Felicidad")]
    [Range(0f, 100f)] public float homeHappinessGain = 12f;
    [Range(0f, 100f)] public float sleepHappinessGain = 5f;
    [Range(0f, 100f)] public float killHappinessGain = 7f;
    [Range(0f, 100f)] public float childHappinessGain = 10f;
    [Range(0f, 100f)] public float favoriteFoodHappinessGain = 3f;
    [Range(0f, 100f)] public float dislikedFoodHappinessLoss = 3f;
    [Range(0f, 100f)] public float invasionHappinessLoss = 15f;
    [Range(0f, 100f)] public float structureLossHappinessLoss = 7f;
    [Range(0f, 100f)] public float highTaxThreshold = 30f;
    [Min(0f)] public float highTaxHappinessLossPerSecond = .12f;
    [Range(0f, 1f)] public float familyHappinessGainPerSecond = .04f;
    [Range(0f, 1f)] public float leisureHappinessGainPerSecond = .55f;
    [Range(0f, 1f)] public float conversationHappinessGainPerSecond = .35f;
    [Header("Arena clandestina")]
    [Min(0f)] public float arenaCost = 150f;
    [Min(0f)] public float spectatorHappinessPerSecond = 0.8f;
    [Min(0f)] public float fighterAdrenalineBoost = 25f;
    [Range(0f, 1f)] public float fighterChance = 0.3f;
    [Header("Ocio público: coste pagado por el tesoro")]
    [Min(0f)] public float theatreCostCapitalist = 150f;
    [Min(0f)] public float musicStageCostCapitalist = 100f;
    [Min(0f)] public float theatreCostDemocratic = 110f;
    [Min(0f)] public float musicStageCostDemocratic = 80f;
    [Min(0f)] public float theatreCostSocialist = 80f;
    [Min(0f)] public float musicStageCostSocialist = 50f;

    [Header("Duración de actividades")]
    [Min(1f)] public float leisureActivityMinSeconds = 18f;
    [Min(1f)] public float leisureActivityMaxSeconds = 32f;
    [Min(1f)] public float familyCheckInterval = 12f;
    [Min(1f)] public float civicBuildingCheckInterval = 20f;
    [Min(0f)] public float structureHappinessRadius = 45f;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        foreach (Society society in WorldManager.Societies.ToList())
            if (society != null) society.HumanityTick(dt);
    }

    public float WorkHours(GovType government)
    {
        switch (government)
        {
            case GovType.Capitalista: return capitalistWorkHours;
            case GovType.Socialista: return socialistWorkHours;
            default: return democraticWorkHours;
        }
    }

    public float WorkQuotaSeconds(GovType government)
    {
        return WorkHours(government) * Mathf.Max(1f, DayNight.SecondsPerGameHour);
    }

    public float TheatreCost(GovType government)
    {
        switch (government)
        {
            case GovType.Capitalista: return theatreCostCapitalist;
            case GovType.Socialista: return theatreCostSocialist;
            default: return theatreCostDemocratic;
        }
    }

    public float MusicStageCost(GovType government)
    {
        switch (government)
        {
            case GovType.Capitalista: return musicStageCostCapitalist;
            case GovType.Socialista: return musicStageCostSocialist;
            default: return musicStageCostDemocratic;
        }
    }

    public float ActivityDuration()
    {
        return Random.Range(Mathf.Min(leisureActivityMinSeconds, leisureActivityMaxSeconds),
            Mathf.Max(leisureActivityMinSeconds, leisureActivityMaxSeconds));
    }
}
