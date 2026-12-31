using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum GovType { Capitalista, Socialista, Democrata }
public enum Strategy { Frontal, Rodear, Formacion }
public enum State { Preparando, Listo, Recuperando }
public enum InvasionMotivation { SaquearRecursos, InvadirReino, DestruirConstrucciones, Extincion }

public partial class Society
{
    public static readonly int[] LevelCost = { 60, 150, 300 };
    static readonly string[] ShapeNames = { "círculo", "estrella", "triángulo", "flecha" };

    public string name;
    public Color color;
    public Vector3 center, anchor;
    public float radius = 50f;
    public float progress;
    public int level;
    public bool armamentFrozen;
    public int stone, iron, diamond;
    public int totalKills;
    public float treasuryGold;
    public float totalGoldTax;
    [Range(.1f, .5f)] public float taxRate;
    public State state;
    public Society hunt;
    public Unit prey;
    public Society razeTarget;
    public bool alerted;
    public GovType gov;
    public Strategy strategy;
    public bool charging;

    float nextArenaCheck;
    float stateSince;
    float preparationStartedAt;
    float nextHousingMarketCheck;
    public float warCooldownUntil;
    int shape;
    float warStart, nextWar, nextRoles, nextMeal, nextProductionSitesCheck, nextHospitalCheck;

    public readonly List<Unit> members = new List<Unit>();
    public readonly List<Family> families = new List<Family>();
    public readonly List<GameObject> houses = new List<GameObject>();
    public readonly List<GameObject> structures = new List<GameObject>();
    public readonly List<Vector3> settlementCenters = new List<Vector3>();
    public readonly List<float> settlementRadii = new List<float>();
    public readonly Dictionary<Society, bool> enemies = new Dictionary<Society, bool>();
    readonly Dictionary<Society, InvasionMotivation> motives = new Dictionary<Society, InvasionMotivation>();
    readonly Dictionary<Society, bool> nightAttacks = new Dictionary<Society, bool>();
    readonly LineRenderer border;
    readonly List<LineRenderer> capturedBorders = new List<LineRenderer>();

    public int Warriors => members.Count(member => member.role == Role.Guerrero && !member.HasTrait(Trait.Pacifista));
    public int Farmers => members.Count(member => member.role == Role.Granjero);
    public int Miners => members.Count(member => member.role == Role.Minero);
    public float FamilyGold => families.Where(family => family != null).Sum(family => family.gold);
    public int HousingCapacity => houses.Where(house => house != null)
        .Select(house => house.GetComponent<ProductionStructure>())
        .Where(home => home != null && home.kind == StructureKind.Casa)
        .Sum(home => home.ResidentCapacity);
    public int ProductionLevel => farm;
    public string StrategyName => strategy == Strategy.Formacion ? "formación " + FormName : strategy.ToString();
    public string MotivationName => motives.Count == 0 ? "ninguna" : motives.Values.First().ToString();
    public bool IsNightAttacker => enemies.Any(pair => pair.Value && nightAttacks.ContainsKey(pair.Key) && nightAttacks[pair.Key]);

    public Society(int id, Vector3 position)
    {
        name = "Reino " + id;
        center = position;
        settlementCenters.Add(position);
        settlementRadii.Add(radius);
        color = Color.HSVToRGB((id * .61f) % 1f, .75f, .95f);
        gov = (GovType)Random.Range(0, 3);
        SimulationBalance balance = WorldManager.Balance;
        taxRate = gov == GovType.Capitalista
            ? Random.Range(Mathf.Min(balance.capitalistTaxMin, balance.capitalistTaxMax), Mathf.Max(balance.capitalistTaxMin, balance.capitalistTaxMax))
            : gov == GovType.Democrata
                ? Random.Range(Mathf.Min(balance.democraticTaxMin, balance.democraticTaxMax), Mathf.Max(balance.democraticTaxMin, balance.democraticTaxMax))
                : Random.Range(Mathf.Min(balance.socialistTaxMin, balance.socialistTaxMax), Mathf.Max(balance.socialistTaxMin, balance.socialistTaxMax));
        float initialDelayMin = Mathf.Max(600f, balance.initialWarDelayMin);
        float initialDelayMax = Mathf.Max(initialDelayMin, Mathf.Max(900f, balance.initialWarDelayMax));
        nextWar = Time.time + Random.Range(initialDelayMin, initialDelayMax);
        nextMeal = Time.time + 10f;
        stateSince = Time.time;
        preparationStartedAt = Time.time;
        warCooldownUntil = Time.time;
        border = WorldManager.Line(color, .8f);
        border.loop = true;
        border.positionCount = 64;
        Grow(0f);
    }

    public void Grow(float amount)
    {
        radius = Mathf.Clamp(radius + amount, 30f, 300f);
        if (settlementRadii.Count > 0) settlementRadii[0] = radius;
        UpdateBorder();
    }

    LineRenderer CreateCircleBorder(Vector3 circleCenter, float circleRadius, float width)
    {
        LineRenderer line = WorldManager.Line(color, width);
        line.loop = true;
        line.positionCount = 64;
        SetCircleBorder(line, circleCenter, circleRadius);
        return line;
    }

    void SetCircleBorder(LineRenderer line, Vector3 circleCenter, float circleRadius)
    {
        if (!line) return;
        for (int i = 0; i < 64; i++)
        {
            float angle = i / 64f * Mathf.PI * 2f;
            line.SetPosition(i, circleCenter + new Vector3(Mathf.Cos(angle) * circleRadius, .2f, Mathf.Sin(angle) * circleRadius));
        }
    }

    void UpdateBorder()
    {
        SetCircleBorder(border, center, radius);
        for (int i = 0; i < capturedBorders.Count; i++)
        {
            int settlementIndex = i + 1;
            if (settlementIndex < settlementCenters.Count)
                SetCircleBorder(capturedBorders[i], settlementCenters[settlementIndex], settlementRadii[settlementIndex]);
        }
    }

    public void AddCapturedSettlement(Vector3 settlementCenter, float settlementRadius)
    {
        int existing = settlementCenters.FindIndex(point => Vector3.Distance(point, settlementCenter) < 2f);
        if (existing < 0)
        {
            settlementCenters.Add(settlementCenter);
            settlementRadii.Add(Mathf.Clamp(settlementRadius, 30f, 300f));
            capturedBorders.Add(CreateCircleBorder(settlementCenter, settlementRadius, .55f));
        }
        else
        {
            settlementRadii[existing] = Mathf.Max(settlementRadii[existing], settlementRadius);
            if (existing > 0 && existing - 1 < capturedBorders.Count)
                SetCircleBorder(capturedBorders[existing - 1], settlementCenters[existing], settlementRadii[existing]);
        }
        radius = Mathf.Clamp(Mathf.Max(radius, settlementRadius), 30f, 300f);
        if (settlementRadii.Count > 0) settlementRadii[0] = radius;
        UpdateBorder();
    }

    public bool ContainsPosition(Vector3 position, float extraRadius = 0f)
    {
        if (settlementCenters.Count == 0) return Vector3.Distance(position, center) <= radius + extraRadius;
        for (int i = 0; i < settlementCenters.Count; i++)
        {
            float localRadius = i < settlementRadii.Count ? settlementRadii[i] : radius;
            if (Vector3.Distance(position, settlementCenters[i]) <= localRadius + extraRadius) return true;
        }
        return false;
    }

    const float ArcherShare = .30f;
    const float CavalryShare = .20f;

    static int DesiredSpecialistCount(int eligible, float share)
    {
        if (eligible <= 1) return 0;
        return Mathf.Clamp(Mathf.RoundToInt(eligible * share), 1, eligible - 1);
    }

    public void EnsureMilitarySpecializations()
    {
        List<Unit> soldiers = members.Where(unit => unit != null && unit.role == Role.Guerrero).ToList();
        if (soldiers.Count == 0) return;

        int desiredArchers = level >= 1 ? DesiredSpecialistCount(soldiers.Count, ArcherShare) : 0;
        List<Unit> archers = soldiers.Where(unit => unit.IsArcher).ToList();
        if (archers.Count < desiredArchers)
        {
            int missing = desiredArchers - archers.Count;
            var candidates = soldiers.Where(unit => !archers.Contains(unit))
                .OrderBy(unit => unit.SwordMastery).ThenBy(unit => UnityEngine.Random.value).Take(missing).ToList();
            archers.AddRange(candidates);
        }
        else if (archers.Count > desiredArchers)
        {
            int excess = archers.Count - desiredArchers;
            var demote = archers.OrderByDescending(unit => unit.SwordMastery).ThenBy(unit => UnityEngine.Random.value).Take(excess).ToList();
            foreach (Unit unit in demote) archers.Remove(unit);
        }

        List<Unit> infantry = soldiers.Where(unit => !archers.Contains(unit)).ToList();
        int desiredCavalry = level >= 3 ? DesiredSpecialistCount(infantry.Count, CavalryShare) : 0;
        List<Unit> cavalry = infantry.Where(unit => unit.IsMounted).ToList();
        if (cavalry.Count < desiredCavalry)
        {
            int missing = desiredCavalry - cavalry.Count;
            var candidates = infantry.Where(unit => !cavalry.Contains(unit))
                .OrderBy(unit => unit.SwordMastery).ThenBy(unit => UnityEngine.Random.value).Take(missing).ToList();
            cavalry.AddRange(candidates);
        }
        else if (cavalry.Count > desiredCavalry)
        {
            int excess = cavalry.Count - desiredCavalry;
            var dismount = cavalry.OrderByDescending(unit => unit.SwordMastery).ThenBy(unit => UnityEngine.Random.value).Take(excess).ToList();
            foreach (Unit unit in dismount) cavalry.Remove(unit);
        }

        bool armorUnlocked = level >= 2;
        foreach (Unit unit in soldiers)
        {
            if (unit.manualLoadout) continue;
            bool isArcher = archers.Contains(unit);
            bool isCavalry = cavalry.Contains(unit);
            unit.SetMilitaryProfile(isArcher, isCavalry, armorUnlocked);
        }
    }

    public Vector3 RandomSettlementCenter()
    {
        if (settlementCenters.Count == 0) return center;
        return settlementCenters[Random.Range(0, settlementCenters.Count)];
    }

    public void TryExpandHousing()
    {
        if (Time.time < nextHousingMarketCheck) return;
        nextHousingMarketCheck = Time.time + Mathf.Max(1f, WorldManager.Balance.housingMarketCheckSeconds);
        PruneFamilies();
        List<ProductionStructure> homes = houses.Where(house => house != null)
            .Select(house => house.GetComponent<ProductionStructure>())
            .Where(home => home != null && home.kind == StructureKind.Casa).ToList();
        foreach (Family family in families.Where(item => item != null && item.home == null)
            .OrderByDescending(item => item.gold).ToList())
        {
            ProductionStructure available = homes.Where(home => home.IsAvailableForPurchase
                && family.gold >= home.FamilyPurchasePrice).OrderBy(home => home.FamilyPurchasePrice).FirstOrDefault();
            if (available != null) available.SellToFamily(family);
        }
        foreach (Family family in families.Where(item => item != null && item.home != null).ToList())
        {
            ProductionStructure home = family.home;
            if (home == null || home.owner != this || home.HouseLevel >= 4) continue;
            int stateCost = ProductionStructure.StateUpgradeCost(home.HouseLevel);
            float familyUpgradePayment = Mathf.Max(50f, WorldManager.Balance.familyHouseUpgradePayment);
            if (family.gold >= familyUpgradePayment && treasuryGold >= stateCost)
            {
                family.gold -= familyUpgradePayment;
                treasuryGold += familyUpgradePayment;
                treasuryGold -= stateCost;
                home.UpgradeHouse();
                PlayerTools.Log(family.Name + " amplió su vivienda al nivel " + home.HouseLevel);
            }
        }
        int homesForSale = homes.Count(home => home.IsAvailableForPurchase);
        int familiesWithoutHome = families.Count(family => family != null && family.home == null);
        if (homesForSale < familiesWithoutHome && treasuryGold >= ProductionStructure.StateBuildCost(1)
            && Placement.TryFindSpot(this, StructureKind.Casa, out Vector3 houseSpot))
        {
            treasuryGold -= ProductionStructure.StateBuildCost(1);
            ProductionStructure newHome = ProductionStructure.Create(this, StructureKind.Casa, houseSpot);
            newHome.SetAvailableForPurchase(true);
            PlayerTools.Log(name + " construyó vivienda estatal por " + ProductionStructure.StateBuildCost(1) + " de oro");
        }
    }

    public Vector3 NewResidentPosition()
    {
        GameObject home = houses.Where(house => house != null).OrderBy(house => Random.value).FirstOrDefault();
        if (home != null)
        {
            Vector2 offset = Random.insideUnitCircle * 2f;
            return home.transform.position + new Vector3(offset.x, 0f, offset.y);
        }
        return center;
    }

    public void RegisterStructure(GameObject structure, bool isHouse)
    {
        if (structure == null) return;
        if (!structures.Contains(structure)) structures.Add(structure);
        if (isHouse && !houses.Contains(structure)) houses.Add(structure);
    }

    public void UnregisterStructure(GameObject structure, bool isHouse)
    {
        structures.Remove(structure);
        if (isHouse) houses.Remove(structure);
    }

    public Vector3 GetHomePosition(Unit unit)
    {
        ProductionStructure preferred = unit != null && unit.family != null ? unit.family.home : null;
        if (preferred != null && preferred.owner == this)
            return preferred.transform.position + Vector3.forward * 1.8f;
        GameObject home = houses.Where(house => house != null)
            .Select(house => house.GetComponent<ProductionStructure>())
            .Where(site => site != null && site.kind == StructureKind.Casa
                && (site.residentFamily == null || site.residentFamily == (unit != null ? unit.family : null)))
            .OrderBy(site => (site.transform.position - (unit != null ? unit.transform.position : center)).sqrMagnitude)
            .Select(site => site.gameObject).FirstOrDefault();
        if (home == null) return center;
        return home.transform.position + Vector3.forward * 1.8f;
    }

    public void Add(Unit unit)
    {
        if (unit == null || members.Contains(unit)) return;
        if (unit.society != null && unit.society != this)
        {
            Society previous = unit.society;
            previous.members.Remove(unit);
            if (previous.prey == unit) previous.prey = null;
            previous.AssignRoles();
        }
        unit.society = this;
        unit.SetColor(color);
        members.Add(unit);
        if (unit.family == null) Family.CreateSingle(this, unit);
        else RegisterFamily(unit.family);
        unit.RefreshEquipment();
        AssignRoles();
    }

    public void RegisterFamily(Family family)
    {
        if (family != null && !families.Contains(family)) families.Add(family);
    }

    public void UnregisterFamily(Family family)
    {
        if (family != null) families.Remove(family);
    }

    public void PruneFamilies()
    {
        families.RemoveAll(family => family == null || !family.members.Any(member => member != null && member.society == this));
    }

    public float CreditProduction(Unit producer, float producedAmount)
    {
        if (producer == null || producedAmount <= 0f) return Mathf.Max(0f, producedAmount);
        if (producer.family == null) Family.CreateSingle(this, producer);
        if (producer.PickingBerries)
            producedAmount = WorldManager.Balance.berryYield * WorldManager.Balance.LevelMultiplier(farm);
        float convertedFraction = Mathf.Clamp01(WorldManager.Balance.productionGoldFraction);
        float grossGold = producedAmount * convertedFraction;
        ApplyFamilyIncome(producer.family, grossGold);
        return producedAmount;
    }

    void ApplyFamilyIncome(Family family, float grossGold)
    {
        if (family == null || grossGold <= 0f) return;
        if (dip >= 2) grossGold *= 1.25f;
        float tax = grossGold * taxRate;
        family.AddGold(grossGold - tax);
        treasuryGold += tax;
        totalGoldTax += tax;
    }

    public void AssignRoles()
    {
        if (members.Count == 0) return;
        foreach (Unit member in members.Where(member => member != null && member.role == Role.Minero))
            member.SetPermanentMiner(true);
        Unit leader = members.FirstOrDefault(member => member.role == Role.Gobierno && !member.IsPermanentMiner);
        if (leader == null)
        {
            leader = members.FirstOrDefault(member => !member.IsPermanentMiner);
            if (leader == null)
            {
                Unit candidate = members.FirstOrDefault();
                if (candidate == null) return;
                candidate.SetPermanentMiner(false);
                leader = candidate;
            }
            leader.SetRole(Role.Gobierno);
        }
        List<Unit> permanentMiners = members.Where(member => member != null && member != leader && member.IsPermanentMiner).ToList();
        List<Unit> availableWorkers = members.Where(member => member != null && member != leader && !member.IsPermanentMiner)
            .OrderByDescending(member => member.role == Role.Guerrero)
            .ThenByDescending(member => member.role == Role.Granjero)
            .ThenByDescending(member => member.role == Role.Minero).ToList();
        int nonLeaderCount = members.Count - 1;
        int configuredMinerCount = Mathf.CeilToInt(nonLeaderCount * Mathf.Clamp(WorldManager.Balance.minerSharePercent, 5, 40) / 100f);
        int minimumMiners = Mathf.Clamp(Mathf.Max(5, WorldManager.Balance.minimumPermanentMiners), 0, nonLeaderCount);
        int targetMinerCount = Mathf.Min(nonLeaderCount, Mathf.Max(minimumMiners, configuredMinerCount));
        int additionalMiners = Mathf.Max(0, targetMinerCount - permanentMiners.Count);
        for (int i = 0; i < additionalMiners && availableWorkers.Count > 0; i++)
        {
            Unit miner = availableWorkers[availableWorkers.Count - 1];
            availableWorkers.RemoveAt(availableWorkers.Count - 1);
            miner.SetPermanentMiner(true);
            permanentMiners.Add(miner);
        }
        float farmerShare = gov == GovType.Capitalista ? .75f : gov == GovType.Socialista ? 2f / 7f : .5f;
        if (state == State.Preparando) farmerShare = Mathf.Max(farmerShare, .7f);
        int farmerCount;
        if (state == State.Recuperando) farmerCount = availableWorkers.Count;
        else if (availableWorkers.Count >= 4)
            farmerCount = Mathf.Clamp(Mathf.RoundToInt(availableWorkers.Count * farmerShare), 2, availableWorkers.Count - 2);
        else if (availableWorkers.Count == 3) farmerCount = 2;
        else farmerCount = availableWorkers.Count;
        int warriorCount = availableWorkers.Count - farmerCount;
        for (int i = 0; i < availableWorkers.Count; i++)
        {
            if (i < warriorCount) availableWorkers[i].SetRole(Role.Guerrero);
            else availableWorkers[i].SetRole(Role.Granjero);
        }
        bool hasHospital = Hospital.All.Any(h => h.owner == this);
        int targetMedics = hasHospital ? Mathf.Max(1, members.Count / 15) : 0;
        int currentMedics = members.Count(m => m != null && m.role == Role.Medico);
        if (currentMedics < targetMedics)
        {
            var farmersToConvert = members.Where(m => m != null && m.role == Role.Granjero)
                .OrderBy(m => m.TotalTrainingSeconds).Take(targetMedics - currentMedics).ToList();
            foreach (Unit farmer in farmersToConvert) farmer.SetRole(Role.Medico);
        }
        EnsureMilitarySpecializations();
    }

    public void RegisterKill() => RegisterKill(null, null);

    public void RegisterKill(Unit killer, Unit victim)
    {
        int before = ProductionLevel;
        totalKills++;
        if (killer != null && victim != null)
        {
            killer.RecordPersonalKill();
            if (killer.family == null) Family.CreateSingle(this, killer);
            float reward = WorldManager.Balance.goldPerEnemyHp100 * victim.MaxHp / 100f;
            ApplyFamilyIncome(killer.family, reward);
        }
        if (ProductionLevel > before)
        {
            PlayerTools.Log($"¡{name} desbloqueó producción nivel {ProductionLevel} ({totalKills} bajas)!");
            if (ProductionLevel == 1) PlayerTools.Log(name + " desbloqueó agricultura");
            else if (ProductionLevel == 2) PlayerTools.Log(name + " desbloqueó ganadería");
            else if (ProductionLevel == 3) PlayerTools.Log(name + " desbloqueó pesquería");
        }
    }

    public void AddMineral(Kind mineral, int amount)
    {
        if (amount == 0) return;
        if (mineral == Kind.Piedra) stone += amount;
        else if (mineral == Kind.Hierro) iron += amount;
        else if (mineral == Kind.Diamante) diamond += amount;
    }

    public bool TrySpendWeaponMaterial(int tier)
    {
        if (tier == 1 && stone >= 1) { stone--; return true; }
        if (tier == 2 && iron >= 1) { iron--; return true; }
        if (tier == 3 && diamond >= 1) { diamond--; return true; }
        return false;
    }

    public Unit FindMinerForTier(int tier)
    {
        return members.Where(member => member.role == Role.Minero && member.MinerLevel >= tier - 1)
            .OrderBy(member => Vector3.Distance(member.transform.position, center)).FirstOrDefault();
    }

    public void DeclareWar(Society other, bool otherInvades)
    {
        DeclareWar(other, otherInvades, InvasionMotivation.InvadirReino, DayNight.Night && Random.value < .55f);
    }

    public void DeclareWar(Society other, bool otherInvades, InvasionMotivation motivation, bool attackAtNight)
    {
        if (other == null || other == this || enemies.ContainsKey(other)) return;
        if (hunt != null || other.hunt != null) return;
        if (Time.time < warCooldownUntil || Time.time < other.warCooldownUntil)
        { PlayerTools.Log("La tregua diplomática impide iniciar otra guerra todavía"); return; }
        int totalWarriors = Warriors + other.Warriors;
        string epicText = totalWarriors >= 30 ? " ¡GUERRA ÉPICA!" : "";
        string nightText = attackAtNight ? " (ataque nocturno)" : "";
        PlayerTools.Log($"¡GUERRA! {name} vs {other.name} | {motivation}{nightText}{epicText}");
        if (totalWarriors >= 30)
        {
            RTSCamera cam = Camera.main != null ? Camera.main.GetComponent<RTSCamera>() : null;
            if (cam != null) cam.TriggerShake(1.5f, 1.0f);
        }
        ApplyInvasionRelationship(other);
        SetState(State.Listo);
        other.SetState(State.Listo);
        enemies[other] = true;
        other.enemies[this] = otherInvades;
        motives[other] = motivation;
        other.motives[this] = motivation;
        nightAttacks[other] = attackAtNight;
        other.nightAttacks[this] = false;
        other.NotifyInvasionHappiness();
        PrepareArmy();
        other.PrepareArmy();
    }

    void PrepareArmy()
    {
        strategy = level >= 2 ? Strategy.Formacion : Strategy.Frontal;
        shape = Random.Range(0, 4);
        anchor = center;
        charging = false;
        warStart = Time.time;
    }

    public bool ShouldStayAwake(Unit unit)
    {
        if (unit == null || !DayNight.Night) return false;
        bool warIsActive = enemies.Keys.Any(enemy => enemy != null && enemy.enemies.ContainsKey(this));
        if (unit.role == Role.Guerrero && warIsActive) return true;
        if (alerted) return true;
        return IsNightAttacker && unit.role == Role.Guerrero;
    }

    public Vector3 Slot(Unit unit, Society enemy)
    {
        List<Unit> army = members.Where(member => member.role == Role.Guerrero).ToList();
        if (army.Count == 0) return center;
        float t = Mathf.Clamp01(army.IndexOf(unit) / (float)army.Count);
        if (strategy == Strategy.Formacion) return FormationPoint(unit, army, enemy);
        if (strategy == Strategy.Rodear)
        {
            Vector3 direction = unit.transform.position - enemy.center;
            float angle = Mathf.MoveTowardsAngle(Mathf.Atan2(direction.z, direction.x) * Mathf.Rad2Deg, t * 360f, 30f) * Mathf.Deg2Rad;
            return enemy.center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 22f;
        }
        Vector2[] points;
        if (shape == 3)
            points = new[] { new Vector2(0, 12), new Vector2(8, 3), new Vector2(3, 3), new Vector2(3, -10), new Vector2(-3, -10), new Vector2(-3, 3), new Vector2(-8, 3) };
        else
        {
            int count = shape == 0 ? 24 : shape == 1 ? 10 : 3;
            points = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float angle = i / (float)count * Mathf.PI * 2f;
                float distance = shape == 1 && i % 2 == 1 ? 5f : 12f;
                points[i] = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * distance;
            }
        }
        float pointPosition = t * points.Length;
        int index = Mathf.Min((int)pointPosition, points.Length - 1);
        Vector2 local = Vector2.Lerp(points[index], points[(index + 1) % points.Length], pointPosition - index);
        return anchor + Quaternion.LookRotation(enemy.center - center) * new Vector3(local.x, 0f, local.y);
    }

    public void MakePeace(Society other)
    {
        if (other == null) return;
        foreach (Unit member in members) if (member != null) member.ResetWarFlags();
        other.members.Where(m => m != null).ToList().ForEach(m => m.ResetWarFlags());
        if (hunt == other) { hunt = null; prey = null; }
        if (other.hunt == this) { other.hunt = null; other.prey = null; }
        enemies.Remove(other);
        other.enemies.Remove(this);
        motives.Remove(other);
        other.motives.Remove(this);
        nightAttacks.Remove(other);
        other.nightAttacks.Remove(this);
        alerted = false;
        other.alerted = false;
        razeTarget = null;
        other.razeTarget = null;
        charging = false;
        other.charging = false;
        float cooldown = Mathf.Max(1000f, WorldManager.Balance.minimumWarCooldownSeconds);
        warCooldownUntil = other.warCooldownUntil = Time.time + cooldown;
        nextWar = other.nextWar = warCooldownUntil;
        preparationStartedAt = other.preparationStartedAt = Time.time;
        if (members.Count > 0) SetState(State.Preparando);
        if (other.members.Count > 0) other.SetState(State.Preparando);
        PlayerTools.Log($"{name} y {other.name} hicieron las paces. Tregua: {cooldown:0} s");
    }

    public bool RequestPeace(Society other)
    {
        if (other == null || other == this) return false;
        if (Random.value <= Mathf.Clamp01(WorldManager.Balance.peaceAcceptanceChance + (dip >= 1 ? .2f : 0f)))
        {
            if (enemies.ContainsKey(other) || other.enemies.ContainsKey(this)) MakePeace(other);
            else
            {
                float cooldown = Mathf.Max(1000f, WorldManager.Balance.minimumWarCooldownSeconds);
                warCooldownUntil = other.warCooldownUntil = Time.time + cooldown;
                nextWar = other.nextWar = warCooldownUntil;
                preparationStartedAt = other.preparationStartedAt = Time.time;
                SetState(State.Preparando);
                other.SetState(State.Preparando);
                PlayerTools.Log($"{other.name} aceptó la oferta de paz de {name}. Tregua: {cooldown:0} s");
            }
            return true;
        }
        PlayerTools.Log($"{other.name} rechazó la oferta de paz de {name}");
        return false;
    }

    public void SetState(State newState)
    {
        state = newState;
        stateSince = Time.time;
        if (newState == State.Preparando) preparationStartedAt = Time.time;
        AssignRoles();
    }

    public void ForgetSociety(Society other)
    {
        if (other == null) return;
        enemies.Remove(other);
        motives.Remove(other);
        nightAttacks.Remove(other);
        if (hunt == other) { hunt = null; prey = null; }
        if (razeTarget == other) razeTarget = null;
    }

    public InvasionMotivation GetMotivationAgainst(Society target)
    {
        return target != null && motives.TryGetValue(target, out InvasionMotivation motivation)
            ? motivation : InvasionMotivation.InvadirReino;
    }

    public void CaptureUnit(Unit captive)
    {
        if (captive == null || captive.society == this) return;
        string previousName = captive.society != null ? captive.society.name : "los neutrales";
        captive.RecoverAfterCapture();
        Add(captive);
        PlayerTools.Log(name + " capturó a " + captive.unitName + " de " + previousName);
    }

    public void SetArmamentLevel(int newLevel)
    {
        int previousLevel = level;
        int clamped = Mathf.Clamp(newLevel, 0, 4);
        if (previousLevel == clamped) { EnsureMilitarySpecializations(); return; }
        level = clamped;
        progress = 0f;
        EnsureMilitarySpecializations();
        if (previousLevel < 1 && level >= 1) PlayerTools.Log(name + " desbloqueó arqueros");
        if (previousLevel < 3 && level >= 3) PlayerTools.Log(name + " desbloqueó caballería");
        if (previousLevel < 4 && level >= 4) PlayerTools.Log(name + " desbloqueó armaduras avanzadas");
        PlayerTools.Log($"{name}: nivel armamentístico ajustado a {level}");
    }


    public void Defeat(Society winner)
    {
        if (winner == null) return;
        InvasionMotivation motivation = winner.GetMotivationAgainst(this);
        MakePeace(winner);
        SetState(State.Recuperando);
        if (motivation == InvasionMotivation.SaquearRecursos)
        {
            winner.food += food;
            food = 0f;
            SetArmamentLevel(Mathf.Max(0, level - 1));
            List<Unit> captives = members.Where(member => member.role != Role.Gobierno && Random.value < .6f).ToList();
            foreach (Unit captive in captives) { members.Remove(captive); winner.Add(captive); }
            AssignRoles();
            winner.AssignRoles();
            PlayerTools.Log($"{winner.name} saqueó {name}: robó toda la comida y capturó {captives.Count} habitantes");
            return;
        }
        if (motivation == InvasionMotivation.DestruirConstrucciones)
        {
            winner.razeTarget = this;
            PlayerTools.Log($"{winner.name} comenzó a destruir las construcciones de {name}");
            return;
        }
        if (motivation == InvasionMotivation.Extincion)
        {
            List<Unit> allMembers = members.ToList();
            foreach (Unit unit in allMembers)
                if (unit.role != Role.Gobierno || Random.value < .5f) unit.Die();
            winner.totalKills += allMembers.Count;
            PlayerTools.Log($"{winner.name} ejecutó la extinción de {name}: {allMembers.Count} bajas");
            WorldManager.Dissolve(this, true);
            return;
        }
        if (Random.Range(0, 2) == 1)
        {
            winner.prey = members.FirstOrDefault(member => member.role == Role.Gobierno);
            winner.hunt = this;
            PlayerTools.Log($"{winner.name} va a matar al rey de {name}");
        }
        else
        {
            winner.SetState(State.Preparando);
            PlayerTools.Log($"{name} perdió, pero perdonan a su rey");
        }
    }

    public void RaiseAlarm(Society intruder)
    {
        if (alerted) return;
        alerted = true;
        string source = intruder != null ? " de " + intruder.name : "";
        PlayerTools.Log($"¡ALARMA! {name} descubrió una incursión{source}" + (DayNight.Night ? " nocturna" : ""));
    }

    void CheckNightWatch()
    {
        if (!DayNight.Night || alerted || enemies.Count == 0) return;
        Unit watcher = members.FirstOrDefault(member => member.HasTrait(Trait.Insomnio) && !member.IsSleeping);
        if (watcher == null) return;
        foreach (Society enemy in enemies.Keys)
        {
            if (enemy == null) continue;
            bool spotted = enemy.members.Any(unit => unit.role == Role.Guerrero
                && Vector3.Distance(unit.transform.position, watcher.transform.position) < 45f);
            if (spotted) { RaiseAlarm(enemy); return; }
        }
    }

    bool TryCreateFamilyBirth()
    {
        Unit parentA = null, parentB = null;
        List<Unit> existingCouples = new List<Unit>();
        for (int i = 0; i < members.Count; i++)
        {
            Unit member = members[i];
            if (member == null || member.Partner == null || member.Partner.society != this) continue;
            int partnerIndex = members.IndexOf(member.Partner);
            if (partnerIndex > i) existingCouples.Add(member);
        }
        if (existingCouples.Count > 0)
        {
            parentA = existingCouples[Random.Range(0, existingCouples.Count)];
            parentB = parentA.Partner;
        }
        else
        {
            List<Unit> singles = members.Where(member => member != null && member.Partner == null).ToList();
            if (singles.Count < 2) return false;
            parentA = singles[Random.Range(0, singles.Count)];
            List<Unit> compatible = singles.Where(member => member != parentA && member.family != parentA.family).ToList();
            if (compatible.Count == 0) return false;
            parentB = compatible[Random.Range(0, compatible.Count)];
        }
        if (parentA == null || parentB == null) return false;
        Family family = Family.FormPair(this, parentA, parentB);
        Unit child = Unit.Create(NewResidentPosition());
        child.SetParents(parentA, parentB);
        child.GenerateInheritedTraits(parentA, parentB);
        child.InitializeChildVariations();
        child.SetEditableCurrentHp(child.MaxHp);
        parentA.RecordChildBirth();
        parentB.RecordChildBirth();
        family.AddMember(child);
        Add(child);
        PlayerTools.Log(child.unitName + " nació en " + family.Name);
        return true;
    }

    void Eat()
    {
        if (DayNight.Night) return;
        TryExpandHousing();
        if (food >= members.Count + 20f && members.Count < HousingCapacity)
        {
            food -= 10f;
            TryCreateFamilyBirth();
        }
        PruneFamilies();
        foreach (Society enemy in enemies.Keys.ToList())
        {
            int mine = members.Count(member => member.role == Role.Guerrero && enemy.ContainsPosition(member.transform.position));
            int theirs = enemy.members.Count(member => member.role == Role.Guerrero && enemy.ContainsPosition(member.transform.position));
            if (mine > theirs) { Grow(4f); enemy.Grow(-4f); }
        }
    }

    InvasionMotivation ChooseMotivation(Society target)
    {
        if (food < members.Count * 1.5f && target.food > target.members.Count && Random.value < .65f)
            return InvasionMotivation.SaquearRecursos;
        if (target.structures.Count >= 5 && Random.value < .2f)
            return InvasionMotivation.DestruirConstrucciones;
        if (RelationshipWith(target) < -80f && Warriors > target.Warriors * 2f && Random.value < .15f)
            return InvasionMotivation.Extincion;
        return InvasionMotivation.InvadirReino;
    }

    bool EconomyReadyForWar()
    {
        if (food < members.Count * 3f + 20f) return false;
        if (Farmers == 0 || Warriors == 0) return false;
        if (members.Count >= 5 && Miners == 0) return false;
        if (HousingCapacity < members.Count) return false;
        return Time.time - preparationStartedAt >= Mathf.Max(600f, WorldManager.Balance.minimumPreparationSeconds);
    }

    void EnsureUnlockedProductionStructures()
    {
        if (Time.time < nextProductionSitesCheck) return;
        nextProductionSitesCheck = Time.time + 8f;
        if (ProductionLevel >= 1)
        {
            int targetPlots = Mathf.Max(1, Farmers / 2);
            int plots = ProductionStructure.All.Count(site => site != null && site.owner == this && site.kind == StructureKind.Parcela);
            if (plots < targetPlots && Placement.TryFindSpot(this, StructureKind.Parcela, out Vector3 plotSpot))
                ProductionStructure.Create(this, StructureKind.Parcela, plotSpot);
        }
        if (ProductionLevel >= 2)
        {
            int targetCorrals = Mathf.Max(1, Farmers / 8);
            int corrals = ProductionStructure.All.Count(site => site != null && site.owner == this && site.kind == StructureKind.Corral);
            while (corrals < targetCorrals && Placement.TryFindSpot(this, StructureKind.Corral, out Vector3 corralSpot))
            {
                ProductionStructure.Create(this, StructureKind.Corral, corralSpot);
                corrals++;
                PlayerTools.Log(name + " construyó un corral de ganado");
            }
            bool hasLocalLivestock = ResourceNode.All.Any(resource => resource != null && resource.Available
                && resource.IsAnimal && ContainsPosition(resource.transform.position, 45f));
            if (!hasLocalLivestock)
            {
                Vector3 settlement = RandomSettlementCenter();
                Vector2 cowOffset = Random.insideUnitCircle * 18f;
                Vector2 pigOffset = Random.insideUnitCircle * 18f;
                ResourceNode.Create(settlement + new Vector3(cowOffset.x, 0f, cowOffset.y), Kind.Vaca);
                ResourceNode.Create(settlement + new Vector3(pigOffset.x, 0f, pigOffset.y), Kind.Cerdo);
            }
        }
        if (ProductionLevel >= 3)
        {
            foreach (ResourceNode zone in ResourceNode.All.Where(resource => resource != null && resource.kind == Kind.Pez
                && resource.Available && ContainsPosition(resource.transform.position, 15f)))
            {
                if (zone.FishingPost != null) continue;
                if (!Placement.IsFree(StructureKind.PuestoPesca, zone.transform.position))
                {
                    if (!Placement.TryFindSpot(this, StructureKind.PuestoPesca, out Vector3 fishSpot)) continue;
                    zone.transform.position = fishSpot;
                }
                ProductionStructure.CreateFishingPost(this, zone);
            }
        }
    }



    public void Tick()
    {
        TreeTick();
        CheckNightWatch();
        PruneFamilies();
        TryExpandHousing();
        EnsureUnlockedProductionStructures();

        if (razeTarget != null) razeTarget.structures.RemoveAll(structure => structure == null);
        if (razeTarget != null && razeTarget.structures.Count == 0) razeTarget = null;

        if (Time.time >= nextHospitalCheck)
        {
            nextHospitalCheck = Time.time + 30f;
            int woundedCount = members.Count(m => m != null && m.IsWounded);
            if (woundedCount >= 3 && treasuryGold >= 200f && !Hospital.All.Any(h => h.owner == this))
            {
                if (Placement.TryFindSpot(this, StructureKind.Casa, out Vector3 spot))
                {
                    treasuryGold -= 200f;
                    Hospital.Create(this, HospitalSize.Pequeno, spot);
                    PlayerTools.Log($"{name} construyó un hospital pequeño");
                }
            }
            else if (woundedCount >= 10 && treasuryGold >= 800f)
            {
                Hospital existing = Hospital.All.FirstOrDefault(h => h.owner == this);
                if (existing != null && existing.size == HospitalSize.Pequeno)
                {
                    treasuryGold -= 600f;
                    Object.Destroy(existing.gameObject);
                    if (Placement.TryFindSpot(this, StructureKind.Casa, out Vector3 spot))
                        Hospital.Create(this, HospitalSize.Grande, spot);
                    PlayerTools.Log($"{name} amplió su hospital a grande");
                }
            }
        }

        if (Time.time >= nextArenaCheck)
        {
            nextArenaCheck = Time.time + 45f;
            int warriorCount = Warriors;
            bool hasArena = ClandestineArena.All.Any(a => a.owner == this);
            float arenaCost = HumanitySystem.Instance != null ? HumanitySystem.Instance.arenaCost : 150f;
            if (warriorCount >= 6 && !hasArena && treasuryGold >= arenaCost)
            {
                if (Placement.TryFindSpot(this, StructureKind.Casa, out Vector3 spot))
                {
                    treasuryGold -= arenaCost;
                    ClandestineArena.Create(this, spot);
                    PlayerTools.Log($"{name} construyó una arena clandestina");
                }
            }
        }

        if (!DayNight.Night && Time.time >= nextMeal)
        {
            nextMeal = Time.time + 10f;
            Eat();
        }

        Society target = enemies.FirstOrDefault(pair => pair.Value).Key;
        if (target != null && !charging)
        {
            anchor = Vector3.MoveTowards(anchor, target.center, 4f * Time.deltaTime);
            bool ready = strategy == Strategy.Formacion
                ? Vector3.Distance(anchor, target.center) < 15f
                : members.Where(member => member.role == Role.Guerrero)
                    .All(member => Vector3.Distance(member.transform.position, Slot(member, target)) < 3f);
            if (ready || Time.time - warStart > 35f) charging = true;
        }

        if (enemies.Count == 0 && Time.time > nextRoles) { nextRoles = Time.time + 10f; AssignRoles(); }

        if (enemies.Count == 0 && hunt == null)
        {
            bool fed = food >= members.Count * 2f;
            float age = Time.time - stateSince;
            if (state == State.Preparando && age > Mathf.Max(300f, WorldManager.Balance.preparationSecondsToReady) && fed && Warriors >= 2) SetState(State.Listo);
            else if (state == State.Listo && food < members.Count) SetState(State.Preparando);
            else if (state == State.Recuperando && age > 90f && fed) SetState(State.Preparando);
        }

        if (Time.time < nextWar || Time.time < warCooldownUntil) return;
        nextWar = Time.time + Mathf.Max(180f, WorldManager.Balance.warDecisionIntervalSeconds);
        if (state != State.Listo || hunt != null || enemies.Count > 0 || !EconomyReadyForWar()
            || !members.Any(member => member.role == Role.Gobierno)) return;

        List<Society> candidates = WorldManager.Societies.Where(other => other != this && other.Warriors > 0
            && other.state != State.Recuperando).ToList();
        if (candidates.Count == 0) return;
        List<Society> friends = candidates.Where(other => RelationshipWith(other) >
            (DiplomacySystem.Instance != null ? DiplomacySystem.Instance.allyMiningThreshold : 50f)).ToList();
        List<Society> rivals = candidates.Where(other => RelationshipWith(other)
            <= (DiplomacySystem.Instance != null ? DiplomacySystem.Instance.hostilityWarThreshold : -60f)).ToList();
        Society chosen = null;
        bool betrayal = false;
        float betrayalChance = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.betrayalChancePercent : 2f;
        if (friends.Count > 0 && Random.value < Mathf.Clamp01(betrayalChance / 100f)) { chosen = friends[Random.Range(0, friends.Count)]; betrayal = true; }
        else if (rivals.Count > 0) chosen = rivals[Random.Range(0, rivals.Count)];
        if (chosen == null) return;
        if (betrayal) PlayerTools.Log(name + " traicionó su amistad con " + chosen.name);
        InvasionMotivation motivation = ChooseMotivation(chosen);
        bool launchAtNight = DayNight.Night && Random.value < .6f;
        DeclareWar(chosen, Random.value < .5f, motivation, launchAtNight);
    }

    public void DestroyBorderOnly()
    {
        if (border) Object.Destroy(border.gameObject);
        foreach (LineRenderer line in capturedBorders)
            if (line) Object.Destroy(line.gameObject);
        capturedBorders.Clear();
    }

    public void DestroyVisuals()
    {
        DestroyBorderOnly();
        foreach (GameObject structure in structures.ToList())
            if (structure != null) Object.Destroy(structure);
        structures.Clear();
        houses.Clear();
    }
}