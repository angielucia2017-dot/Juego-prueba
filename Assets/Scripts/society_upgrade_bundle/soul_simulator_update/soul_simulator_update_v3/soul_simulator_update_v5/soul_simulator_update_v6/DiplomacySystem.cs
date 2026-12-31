using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Control central de la diplomacia. Añadir al mismo GameObject que WorldManager.
public class DiplomacySystem : MonoBehaviour
{
    public static DiplomacySystem Instance { get; private set; }

    [Header("Relaciones")]
    [Min(0f)] public float relationLossPerInterval = 1f;
    [Min(.1f)] public float relationDecayIntervalSeconds = 10f;
    [Range(-100f, 0f)] public float hostilityWarThreshold = -60f;
    [Range(0f, 100f)] public float allyMiningThreshold = 50f;
    [Min(0f)] public float giftRelationBonus = 30f;
    [Min(0f)] public float tradeRelationBonus = 10f;
    [Range(-100f, 0f)] public float invasionRelationValue = -50f;
    [Min(0f)] public float raidRelationPenalty = 5f;
    [Min(0f)] public float territorialLossPerUnitPerSecond = .1f;

    [Header("Personalidad de los reinos")]
    [Range(0f, 1f)] public float closedKingdomChance = .18f;
    [Range(0f, 1f)] public float territorialKingdomChance = .35f;
    [Range(0f, 1f)] public float tradeWillingnessChance = .7f;
    [Range(0f, 1f)] public float foreignMinerPermissionChance = .35f;

    [Header("Comercio y permisos")]
    [Min(1f)] public float automaticTradeIntervalSeconds = 75f;
    [Range(0f, 1f)] public float automaticTradeAttemptChance = .3f;
    [Range(0f, 1f)] public float foreignMinerTaxPerMineral = .05f;
    [Range(.01f, .5f)] public float giftStockFraction = .1f;

    [Header("Traiciones")]
    [Range(0f, 100f)] public float betrayalChancePercent = 2f;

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
        List<Society> kingdoms = WorldManager.Societies.Where(society => society != null).ToList();
        for (int i = 0; i < kingdoms.Count; i++) kingdoms[i].EnsureDiplomacyInitialized();

        float dt = Time.deltaTime;
        float decay = relationLossPerInterval * dt / Mathf.Max(.1f, relationDecayIntervalSeconds);

        // Cada pareja se actualiza una sola vez por frame. La relación es bilateral.
        for (int i = 0; i < kingdoms.Count; i++)
        {
            Society a = kingdoms[i];
            for (int j = i + 1; j < kingdoms.Count; j++)
            {
                Society b = kingdoms[j];
                if (decay > 0f) a.AdjustRelationship(b, -decay);
                a.TryAutomaticTradeWith(b);
            }
        }

        // Los reinos territoriales penalizan la presencia de unidades extranjeras
        // no autorizadas en cualquiera de sus asentamientos.
        foreach (Society host in kingdoms) host.ApplyTerritorialDiplomacyPenalty(dt);
    }

    public static Society FindOwner(Vector3 position)
    {
        return WorldManager.Societies
            .Where(society => society != null && society.ContainsPosition(position))
            .OrderBy(society => (society.center - position).sqrMagnitude)
            .FirstOrDefault();
    }
}
