using System.Linq;
using UnityEngine;

public partial class Society
{
    readonly float[] citizenFoodStock = { 30f, 0f, 0f, 0f }; // Fruta, Carne, Pez, Pan
    float nextHumanCivicCheck;

    public float CitizenFoodTotal => citizenFoodStock.Sum();

    public void TransferCitizenFoodTo(Society receiver)
    {
        if (receiver == null || receiver == this) return;
        // La conquista ya sumó el total como fruta: se retira y se repone por tipo.
        receiver.pantry[0] = Mathf.Max(0f, receiver.pantry[0] - CitizenFoodTotal);
        for (int i = 0; i < citizenFoodStock.Length; i++)
        {
            receiver.DepositCitizenFood(i, citizenFoodStock[i], false);
            citizenFoodStock[i] = 0f;
        }
    }
    public string CitizenFoodStockText => $"Fruta {citizenFoodStock[0]:0} | Carne {citizenFoodStock[1]:0} | Pescado {citizenFoodStock[2]:0} | Pan {citizenFoodStock[3]:0}";

    // Se llama al fundarse el reino. El comedor es infraestructura esencial y no consume tesoro.
    public void InitializeHumanity()
    {
        if (CivicBuilding.All.Any(building => building != null && building.owner == this
            && building.kind == CivicBuildingKind.Comedor)) return;

        Vector3 position;
        if (!TryFindCivicSpot(out position))
            position = center + new Vector3(0f, 0f, 18f);
        CivicBuilding.Create(this, CivicBuildingKind.Comedor, position);
        PlayerTools.Log(name + " construyó un comedor público");
    }

    public void DepositCitizenFood(int foodKind, float amount, bool addToKingdomReserve = true)
    {
        if (amount <= 0f) return;
        int index = Mathf.Clamp(foodKind, 0, citizenFoodStock.Length - 1);
        if (index == 3 && addToKingdomReserve)
            amount *= WorldManager.Balance.breadYield / Mathf.Max(.01f, WorldManager.Balance.cropYield);
        citizenFoodStock[index] += amount;
        // El stock del comedor y la reserva de comida del reino son la misma comida,
        // no dos inventarios duplicados. Al recoger una ración se resta de ambos.
    }

    // Un ciudadano prioriza su comida favorita; si no hay, toma la más abundante.
    public bool TryTakeCitizenMeal(int favoriteFood, out int takenFood)
    {
        takenFood = -1;
        int preferred = Mathf.Clamp(favoriteFood, 0, citizenFoodStock.Length - 1);
        if (citizenFoodStock[preferred] >= 1f) takenFood = preferred;
        else
        {
            float largest = .99f;
            for (int i = 0; i < citizenFoodStock.Length; i++)
            {
                if (citizenFoodStock[i] > largest)
                {
                    largest = citizenFoodStock[i];
                    takenFood = i;
                }
            }
        }

        if (takenFood < 0) return false;
        citizenFoodStock[takenFood] -= 1f;
        return true;
    }

    public CivicBuilding FindFoodHall(Vector3 from)
    {
        return CivicBuilding.All.Where(building => building != null && building.owner == this
                && building.kind == CivicBuildingKind.Comedor)
            .OrderBy(building => (building.transform.position - from).sqrMagnitude)
            .FirstOrDefault();
    }

    public CivicBuilding FindLeisureVenue(CivicBuildingKind kind, Vector3 from)
    {
        return CivicBuilding.All.Where(building => building != null && building.owner == this && building.kind == kind)
            .OrderBy(building => (building.transform.position - from).sqrMagnitude)
            .FirstOrDefault();
    }

    public void HumanityTick(float deltaTime)
    {
        if (!CivicBuilding.All.Any(building => building != null && building.owner == this
            && building.kind == CivicBuildingKind.Comedor)) InitializeHumanity();

        HumanitySystem system = HumanitySystem.Instance;
        if (system == null) return;

        // El malestar fiscal se aplica cada frame con deltaTime real, no solo
        // cuando se comprueba la construcción de edificios cívicos.
        if (taxRate > system.highTaxThreshold / 100f)
        {
            float excess = taxRate - system.highTaxThreshold / 100f;
            foreach (Unit member in members)
                if (member != null) member.ChangeHappiness(-excess * system.highTaxHappinessLossPerSecond * deltaTime);
        }

        if (Time.time < nextHumanCivicCheck) return;
        nextHumanCivicCheck = Time.time + Mathf.Max(2f, system.civicBuildingCheckInterval);

        if (!CivicBuilding.All.Any(building => building != null && building.owner == this
            && building.kind == CivicBuildingKind.Teatro))
        {
            float cost = system.TheatreCost(gov);
            if (treasuryGold >= cost && TryFindCivicSpot(out Vector3 theatrePosition))
            {
                treasuryGold -= cost;
                CivicBuilding.Create(this, CivicBuildingKind.Teatro, theatrePosition);
                PlayerTools.Log(name + " financió un teatro público por " + cost.ToString("0") + " de oro");
            }
        }

        if (!CivicBuilding.All.Any(building => building != null && building.owner == this
            && building.kind == CivicBuildingKind.EscenarioMusical))
        {
            float cost = system.MusicStageCost(gov);
            if (treasuryGold >= cost && TryFindCivicSpot(out Vector3 stagePosition))
            {
                treasuryGold -= cost;
                CivicBuilding.Create(this, CivicBuildingKind.EscenarioMusical, stagePosition);
                PlayerTools.Log(name + " financió un escenario musical por " + cost.ToString("0") + " de oro");
            }
        }

    }

    bool TryFindCivicSpot(out Vector3 spot)
    {
        for (int i = 0; i < 60; i++)
        {
            Vector2 offset = Random.insideUnitCircle * Mathf.Max(12f, radius * .55f);
            Vector3 candidate = RandomSettlementCenter() + new Vector3(offset.x, 0f, offset.y);
            if (!Placement.IsFree(StructureKind.Casa, candidate)) continue;
            bool overlapsCivic = CivicBuilding.All.Any(building => building != null
                && Vector3.Distance(building.transform.position, candidate) < 18f);
            if (overlapsCivic) continue;
            spot = candidate;
            return true;
        }
        spot = Vector3.zero;
        return false;
    }

    public void NotifyInvasionHappiness()
    {
        HumanitySystem system = HumanitySystem.Instance;
        float loss = system != null ? system.invasionHappinessLoss : 15f;
        foreach (Unit member in members)
            if (member != null) member.ChangeHappiness(-loss);
    }

    public void NotifyStructureDestroyed(Vector3 position)
    {
        HumanitySystem system = HumanitySystem.Instance;
        float radius = system != null ? system.structureHappinessRadius : 45f;
        float loss = system != null ? system.structureLossHappinessLoss : 7f;
        foreach (Unit member in members)
        {
            if (member != null && Vector3.Distance(member.transform.position, position) <= radius)
                member.ChangeHappiness(-loss);
        }
    }
}