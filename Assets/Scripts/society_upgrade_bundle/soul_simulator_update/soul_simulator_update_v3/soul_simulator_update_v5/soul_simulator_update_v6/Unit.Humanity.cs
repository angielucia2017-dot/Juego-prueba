using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public partial class Unit
{
    static readonly string[] CitizenFoodNames = { "Fruta", "Carne", "Pescado", "Pan" };
    static readonly Trait[] BirthTraitPool =
    {
        Trait.Fuerte, Trait.Debil, Trait.Rapido, Trait.Lento, Trait.Gloton, Trait.Desganado,
        Trait.AlmaGuerrera, Trait.Grande, Trait.Titan, Trait.OjoDeHalcon, Trait.Dormilon,
        Trait.Insomnio, Trait.ManosVeloces, Trait.Agricultor, Trait.Ganadero, Trait.Pescador,
        Trait.Pacifista, Trait.AmanteNaturaleza, Trait.Resistente, Trait.Trabajador, Trait.Perezoso, Trait.Noctambulo, Trait.Sociable, Trait.Solitario
    };

    float humanHappiness = 100f;
    float nextBirthCheck;
    public bool IsChild => HasParents && AliveSeconds < WorldManager.Balance.childDurationSeconds;
    public float AgeProgress => !HasParents ? 1f : Mathf.Clamp01(AliveSeconds / Mathf.Max(1f, WorldManager.Balance.childDurationSeconds));
    float humanHunger = 100f;
    readonly float[] personalFoodInventory = new float[4];
    int favoriteFoodIndex;
    int favoriteLeisureIndex;
    float bornAtTime;
    float totalFoodHarvested;
    float totalResourcesGathered;
    int personalKills;
    int personalChildren;
    int humanityDayIndex = int.MinValue;
    float dailyWorkSeconds;
    float starvationClock;
    float carriedFoodForDelivery;
    int carriedFoodType;
    float nextFamilyHappinessCheck;
    bool hasReceivedHomeHappiness;
    bool humanProfileInitialized;
    bool humanLeisureActive;
    bool humanMealTrip;
    bool humanEating;
    float humanEatingUntil;
    int humanEatingFoodType;
    float leisureEndsAt;
    float leisureGainClock;
    CivicBuilding leisureVenue;
    Unit conversationPartner;
    string humanityAction = "Preparando su jornada";

    public float Happiness => humanHappiness;
    public float Hunger => humanHunger;
    public int FavoriteFoodIndex => favoriteFoodIndex;
    public string FavoriteFoodName => CitizenFoodNames[Mathf.Clamp(favoriteFoodIndex, 0, CitizenFoodNames.Length - 1)];
    public string FavoriteLeisureName => favoriteLeisureIndex == 0 ? "Teatro" : favoriteLeisureIndex == 1 ? "Música" : "Conversar";
    public float FoodInventoryCount => personalFoodInventory.Sum() + carriedFoodForDelivery;
    public float FoodHarvested => totalFoodHarvested;
    public float TotalResourcesGathered => totalResourcesGathered;
    public int PersonalKills => personalKills;
    public int ChildrenHad => personalChildren;
    public float AliveSeconds => Mathf.Max(0f, Time.time - bornAtTime);
    public float DailyWorkSeconds => dailyWorkSeconds;
    public float DailyWorkRequiredSeconds => society != null && HumanitySystem.Instance != null
        ? HumanitySystem.Instance.WorkQuotaSeconds(society.gov) : 0f;
    public string HumanityStatus => humanityAction;

    public string PersonalInventoryText
    {
        get
        {
            return $"Fruta {personalFoodInventory[0]:0} | Carne {personalFoodInventory[1]:0} | " +
                $"Pescado {personalFoodInventory[2]:0} | Pan {personalFoodInventory[3]:0} | " +
                $"Para entregar {carriedFoodForDelivery:0} | {ToolsText}";
        }
    }

    public void InitializeHumanProfile()
    {
        if (humanProfileInitialized) return;
        humanProfileInitialized = true;
        bornAtTime = Time.time;
        humanHappiness = 100f;
        humanHunger = 100f;
        favoriteFoodIndex = Random.Range(0, CitizenFoodNames.Length);
        favoriteLeisureIndex = Random.Range(0, 3);
        humanityDayIndex = CurrentHumanityDay();
    }

    int CurrentHumanityDay()
    {
        float secondsPerHour = Mathf.Max(1f, DayNight.SecondsPerGameHour);
        return Mathf.FloorToInt((8f + Time.time / secondsPerHour) / 24f);
    }

    public float PerformanceMultiplier
    {
        get
        {
            float mood = humanHappiness >= 50f ? 1f : Mathf.Lerp(.6f, 1f, Mathf.Clamp01(humanHappiness / 50f));
            float child = IsChild ? WorldManager.Balance.childPerformanceMultiplier : 1f;
            float fatigue = Energy < WorldManager.Balance.lowEnergyThreshold
                ? Mathf.Lerp(WorldManager.Balance.exhaustedPerformanceMultiplier, 1f,
                    Mathf.InverseLerp(0f, WorldManager.Balance.lowEnergyThreshold, Energy)) : 1f;
            return mood * child * fatigue;
        }
    }

    public void ChangeHappiness(float amount)
    {
        InitializeHumanProfile();
        humanHappiness = Mathf.Clamp(humanHappiness + amount, 0f, 100f);
        if (hp > MaxHp) hp = MaxHp;
    }

    public void RecordHumanHarvest(float amount)
    {
        if (amount <= 0f) return;
        totalFoodHarvested += amount;
        totalResourcesGathered += amount;
        ChangeHappiness(.15f);
    }

    public void RecordMineralHarvest(float amount)
    {
        if (amount > 0f) totalResourcesGathered += amount;
    }

    public void CarryFoodToComedor(FoodType foodKind, float amount)
    {
        if (amount <= 0f) return;
        carriedFoodType = FoodTypeIndex(foodKind);
        carriedFoodForDelivery += amount;
        humanityAction = "Llevando comida al comedor público";
    }

    int FoodTypeIndex(FoodType kind)
    {
        if (kind == FoodType.Fruta) return 0;
        if (kind == FoodType.Carne) return 1;
        if (kind == FoodType.Pez) return 2;
        if (kind == FoodType.Pan) return 3;
        return 0;
    }

    public void RecordPersonalKill()
    {
        personalKills++;
        HumanitySystem system = HumanitySystem.Instance;
        ChangeHappiness(system != null ? system.killHappinessGain : 7f);
        if (personalKills >= 4 && !Has(Trait.Sanguinario)) ToggleTrait(Trait.Sanguinario);
    }

    public void RecordChildBirth()
    {
        personalChildren++;
        HumanitySystem system = HumanitySystem.Instance;
        ChangeHappiness(system != null ? system.childHappinessGain : 10f);
    }

    public void GenerateNaturalTraits()
    {
        traits.Clear();
        while (traits.Count < 3)
        {
            List<Trait> available = BirthTraitPool.Where(CanAddBirthTrait).ToList();
            if (available.Count == 0) break;
            TryAddBirthTrait(available[Random.Range(0, available.Count)]);
        }
        UpdateTraitScale();
    }

    public void GenerateInheritedTraits(Unit parentA, Unit parentB)
    {
        traits.Clear();
        List<Trait> inherited = new List<Trait>();
        if (parentA != null) inherited.AddRange(parentA.traits);
        if (parentB != null) inherited.AddRange(parentB.traits);
        inherited = inherited.Distinct().Where(trait => trait != Trait.Lisiado).ToList();

        while (traits.Count < 3)
        {
            List<Trait> inheritedOptions = inherited.Where(CanAddBirthTrait).ToList();
            List<Trait> randomOptions = BirthTraitPool.Where(CanAddBirthTrait).ToList();
            if (randomOptions.Count == 0) break;
            bool inherit = inheritedOptions.Count > 0 && Random.value < .5f;
            List<Trait> options = inherit ? inheritedOptions : randomOptions;
            if (options.Count == 0) options = randomOptions;
            TryAddBirthTrait(options[Random.Range(0, options.Count)]);
        }
        hp = MaxHp;
        UpdateTraitScale();
        InitializeHumanProfile();
    }

    bool CanAddBirthTrait(Trait trait)
    {
        if (traits.Contains(trait) || trait == Trait.Lisiado || trait == Trait.Lerdo || trait == Trait.Manco || trait == Trait.Sanguinario || trait == Trait.Sabio) return false;
        return !BirthTraitsClash(trait, Trait.Fuerte, Trait.Debil)
            && !BirthTraitsClash(trait, Trait.Rapido, Trait.Lento)
            && !BirthTraitsClash(trait, Trait.Gloton, Trait.Desganado)
            && !BirthTraitsClash(trait, Trait.Grande, Trait.Titan)
            && !BirthTraitsClash(trait, Trait.Dormilon, Trait.Insomnio)
            && !BirthTraitsClash(trait, Trait.Sanguinario, Trait.Rapido);
    }

    bool TryAddBirthTrait(Trait trait)
    {
        if (!CanAddBirthTrait(trait)) return false;
        ToggleTrait(trait);
        return true;
    }

    bool BirthTraitsClash(Trait candidate, Trait a, Trait b)
    {
        return (candidate == a && traits.Contains(b)) || (candidate == b && traits.Contains(a));
    }

    public static string TraitDescription(Trait trait)
    {
        switch (trait)
        {
            case Trait.Fuerte: return "Más vida y daño físico.";
            case Trait.Debil: return "Menos vida y daño.";
            case Trait.Rapido: return "Se desplaza más rápido.";
            case Trait.Lento: return "Se desplaza más lento.";
            case Trait.Gloton: return "Necesita más comida.";
            case Trait.Desganado: return "Necesita menos comida.";
            case Trait.AlmaGuerrera: return "Gana daño según los guerreros aliados.";
            case Trait.Grande: return "Es más grande, resistente y fuerte.";
            case Trait.Titan: return "Enorme: mucha vida y daño.";
            case Trait.Lisiado: return "Lesión: reduce vida y daño.";
            case Trait.OjoDeHalcon: return "Mejora la precisión con el arco.";
            case Trait.Dormilon: return "Necesita dos horas extra de sueño.";
            case Trait.Insomnio: return "No necesita dormir.";
            case Trait.ManosVeloces: return "Ataca y trabaja más rápido.";
            case Trait.Agricultor: return "Trabaja parcelas con mayor eficiencia.";
            case Trait.Ganadero: return "Trabaja corrales con mayor eficiencia.";
            case Trait.Pescador: return "Trabaja puestos de pesca con mayor eficiencia.";
            case Trait.Lerdo: return "Golpe en la cabeza: más lento y débil.";
            case Trait.Manco: return "Amputación de brazo: sin escudo.";
            case Trait.Sanguinario: return "Gana daño y furia con cada herida sangrante.";
            case Trait.Sabio: return "Ha sobrevivido mucho tiempo.";
            case Trait.Pacifista: return "No pelea ni entra en furia; evita la violencia.";
            case Trait.AmanteNaturaleza: return "Trabaja a media velocidad en granjas y minas; se cura 1 PV/s.";
            case Trait.Resistente: return "Acumula cansancio más lentamente.";
            case Trait.Trabajador: return "Consume menos energía al trabajar.";
            case Trait.Perezoso: return "Se cansa más rápido al trabajar.";
            case Trait.Noctambulo: return "Mantiene su actividad durante la noche.";
            case Trait.Sociable: return "Disfruta más de la compañía.";
            case Trait.Solitario: return "Prefiere pasar tiempo a solas.";
            default: return "Rasgo sin descripción.";
        }
    }

    void UpdateTraitScale()
    {
        float scale = Has(Trait.Titan) ? TraitSettings(Trait.Titan).scaleMultiplier
            : Has(Trait.Grande) ? TraitSettings(Trait.Grande).scaleMultiplier : 1f;
        transform.localScale = Vector3.one * scale;
    }

    public bool HumanityRoutine()
    {
        InitializeHumanProfile();
        float dt = Time.deltaTime;
        int today = CurrentHumanityDay();
        if (today != humanityDayIndex)
        {
            humanityDayIndex = today;
            dailyWorkSeconds = 0f;
            humanLeisureActive = false;
            leisureVenue = null;
            conversationPartner = null;
            humanityAction = "Comienza una nueva jornada";
        }
        if (society == null) return false;
        TickReproduction();

        bool inWar = society.enemies.Count > 0 || society.razeTarget != null || society.prey != null;
        if (humanEating)
        {
            if (inWar || Time.time >= humanEatingUntil) FinishHumanMeal();
            else { humanityAction = "Comiendo " + CitizenFoodNames[humanEatingFoodType]; return true; }
        }
        if (humanLeisureActive && !inWar) { if (TickLeisure(dt)) return true; }
        humanLeisureActive = false;

        TickHunger(dt);
        TickFamilyHappiness();
        TickHomeHappiness();

        if (!inWar && carriedFoodForDelivery > .01f && DeliverFoodToComedor()) return true;

        if (inWar)
        {
            if (humanHunger <= (HumanitySystem.Instance != null ? HumanitySystem.Instance.mealRequestThreshold : 65f))
            {
                int carriedMeal = FindPersonalFoodToEat();
                if (carriedMeal >= 0)
                {
                    personalFoodInventory[carriedMeal] -= 1f;
                    humanHunger = Mathf.Min(100f, humanHunger + (HumanitySystem.Instance != null ? HumanitySystem.Instance.mealRestore : 38f));
                    Feed();
                    ChangeHappiness(carriedMeal == favoriteFoodIndex
                        ? (HumanitySystem.Instance != null ? HumanitySystem.Instance.favoriteFoodHappinessGain : 3f)
                        : -(HumanitySystem.Instance != null ? HumanitySystem.Instance.dislikedFoodHappinessLoss : 3f));
                }
            }
            if (humanHunger <= 30f && FindPersonalFoodToEat() < 0 && TryGetMeal()) return true;
            humanityAction = "En servicio durante la guerra";
            return false;
        }

        if (TryGetMeal()) return true;

        HumanitySystem system = HumanitySystem.Instance;
        float required = system != null ? system.WorkQuotaSeconds(society.gov) : 8f * Mathf.Max(1f, DayNight.SecondsPerGameHour);
        bool workComplete = dailyWorkSeconds >= required;
        bool foodForRest = society.CitizenFoodTotal >= (system != null ? system.minimumFoodForLeisure : 50f);

        if (workComplete && foodForRest) { BeginLeisure(); return TickLeisure(dt); }
        dailyWorkSeconds += dt;
        humanityAction = workComplete ? "Trabajando: el reino necesita reservas de comida" : "Cumpliendo su jornada";
        return false;
    }

    bool DeliverFoodToComedor()
    {
        CivicBuilding hall = society.FindFoodHall(transform.position);
        if (hall == null)
        {
            society.InitializeHumanity();
            hall = society.FindFoodHall(transform.position);
            if (hall == null) return false;
        }
        humanityAction = "Llevando " + CitizenFoodNames[carriedFoodType] + " al comedor";
        if (!MoveTo(hall.Entrance, 2f, 4.4f)) return true;
        society.DepositCitizenFood(carriedFoodType, carriedFoodForDelivery);
        carriedFoodForDelivery = 0f;
        humanityAction = "Entregó comida al comedor público";
        return true;
    }

    void TickHunger(float deltaTime)
    {
        if (DayNight.Night || IsSleeping || humanLeisureActive) return;
        HumanitySystem system = HumanitySystem.Instance;
        float loss = system != null ? system.hungerLossPerSecond : .42f;
        humanHunger = Mathf.Max(0f, humanHunger - loss * deltaTime);
        if (humanHunger < 35f)
        {
            float happinessLoss = system != null ? system.hungerHappinessLossPerSecond : .5f;
            ChangeHappiness(-happinessLoss * deltaTime);
        }
        if (humanHunger <= (system != null ? system.starvationThreshold : 12f))
        {
            starvationClock += deltaTime;
            if (starvationClock >= 1f)
            {
                float damage = system != null ? system.starvationDamagePerSecond : 1.5f;
                Starve(damage * starvationClock);
                starvationClock = 0f;
            }
        }
        else starvationClock = 0f;
    }

    bool TryGetMeal()
    {
        HumanitySystem system = HumanitySystem.Instance;
        float threshold = system != null ? system.mealRequestThreshold : 65f;
        if (humanHunger > threshold) return false;
        int carried = FindPersonalFoodToEat();
        if (carried >= 0) { BeginHumanMeal(carried); return true; }
        int carriedCount = Mathf.FloorToInt(personalFoodInventory.Sum());
        int maxMeals = system != null ? system.maximumPersonalMeals : 2;
        if (carriedCount >= maxMeals) return false;
        CivicBuilding hall = society.FindFoodHall(transform.position);
        if (hall == null) return false;
        humanMealTrip = true;
        humanityAction = "Yendo al comedor público";
        if (!MoveTo(hall.Entrance, 2f, 4.2f)) return true;
        for (int i = carriedCount; i < maxMeals; i++)
        {
            if (!society.TryTakeCitizenMeal(favoriteFoodIndex, out int foodKind)) break;
            personalFoodInventory[foodKind] += 1f;
        }
        int collectedFood = FindPersonalFoodToEat();
        if (collectedFood >= 0) { humanMealTrip = false; BeginHumanMeal(collectedFood); return true; }
        humanityAction = "El comedor no tiene comida disponible";
        humanMealTrip = false;
        return false;
    }

    void BeginHumanMeal(int foodKind)
    {
        HumanitySystem system = HumanitySystem.Instance;
        humanEating = true;
        humanEatingFoodType = foodKind;
        float duration = system != null ? system.eatingDurationSeconds : 2.5f;
        humanEatingUntil = Time.time + Mathf.Max(.2f, duration);
        humanityAction = "Comiendo " + CitizenFoodNames[foodKind];
    }

    void FinishHumanMeal()
    {
        if (!humanEating) return;
        humanEating = false;
        humanEatingUntil = 0f;
        personalFoodInventory[humanEatingFoodType] = Mathf.Max(0f, personalFoodInventory[humanEatingFoodType] - 1f);
        HumanitySystem system = HumanitySystem.Instance;
        float restore = system != null ? system.mealRestore : 38f;
        humanHunger = Mathf.Min(100f, humanHunger + restore);
        Feed();
        if (humanEatingFoodType == favoriteFoodIndex) ChangeHappiness(system != null ? system.favoriteFoodHappinessGain : 3f);
        else ChangeHappiness(-(system != null ? system.dislikedFoodHappinessLoss : 3f));
        humanityAction = "Terminó de comer " + CitizenFoodNames[humanEatingFoodType];
    }

    int FindPersonalFoodToEat()
    {
        if (personalFoodInventory[favoriteFoodIndex] >= 1f) return favoriteFoodIndex;
        int best = -1;
        float amount = .99f;
        for (int i = 0; i < personalFoodInventory.Length; i++)
            if (personalFoodInventory[i] > amount) { best = i; amount = personalFoodInventory[i]; }
        return best;
    }

    void TickHomeHappiness()
    {
        bool hasHome = family != null && family.home != null;
        if (hasHome && !hasReceivedHomeHappiness)
        {
            hasReceivedHomeHappiness = true;
            HumanitySystem system = HumanitySystem.Instance;
            ChangeHappiness(system != null ? system.homeHappinessGain : 12f);
        }
        else if (!hasHome) hasReceivedHomeHappiness = false;
    }

    void TickFamilyHappiness()
    {
        HumanitySystem system = HumanitySystem.Instance;
        float interval = system != null ? system.familyCheckInterval : 12f;
        if (family == null || Time.time < nextFamilyHappinessCheck) return;
        nextFamilyHappinessCheck = Time.time + interval;
        List<Unit> relatives = All.Where(other => other != null && other != this && other.family == family
            && Vector3.Distance(other.transform.position, transform.position) < 18f).ToList();
        if (relatives.Count == 0) return;
        float average = relatives.Average(other => other.Happiness);
        if (average >= 65f)
            ChangeHappiness((system != null ? system.familyHappinessGainPerSecond : .04f) * interval * Mathf.Min(3, relatives.Count));
    }

    Unit ChooseConversationPartner()
    {
        return All.Where(other => other != null && other != this && other.society == society
                && !other.IsSleeping && Vector3.Distance(other.transform.position, transform.position) < 30f)
            .OrderBy(other => (other.transform.position - transform.position).sqrMagnitude)
            .FirstOrDefault();
    }

    void BeginLeisure()
    {
        if (humanLeisureActive) return;
        HumanitySystem system = HumanitySystem.Instance;
        if (system == null) return;

        if (role == Role.Guerrero && !HasTrait(Trait.Lisiado) && !HasTrait(Trait.Manco))
        {
            ClandestineArena arena = ClandestineArena.All
                .Where(a => a != null && a.owner == society && a.HasSpaceForSpectator())
                .OrderBy(a => (a.transform.position - transform.position).sqrMagnitude).FirstOrDefault();
            if (arena != null)
            {
                if (arena.NeedsFighters() && Random.value < 0.3f)
                {
                    arena.AddFighter(this); humanLeisureActive = true;
                    leisureEndsAt = Time.time + Random.Range(10f, 20f);
                    humanityAction = "Peleando en la arena clandestina";
                    return;
                }
                else
                {
                    arena.AddSpectator(this); humanLeisureActive = true;
                    leisureEndsAt = Time.time + Random.Range(8f, 18f);
                    humanityAction = "Viendo combates clandestinos";
                    return;
                }
            }
        }

        humanLeisureActive = true;
        leisureEndsAt = 0f;
        leisureGainClock = system.ActivityDuration();
        leisureVenue = null;
        conversationPartner = null;

        int chosenHobby = Random.value < .6f ? favoriteLeisureIndex : Random.Range(0, 3);
        if (society.gov == GovType.Capitalista && chosenHobby == 2 && Random.value < .45f) chosenHobby = Random.Range(0, 2);
        if (society.gov == GovType.Socialista && Random.value < .35f) chosenHobby = 2;

        if (chosenHobby == 0) leisureVenue = society.FindLeisureVenue(CivicBuildingKind.Teatro, transform.position);
        else if (chosenHobby == 1) leisureVenue = society.FindLeisureVenue(CivicBuildingKind.EscenarioMusical, transform.position);

        if (leisureVenue != null)
        {
            humanityAction = leisureVenue.kind == CivicBuildingKind.Teatro ? "Yendo al teatro" : "Yendo a practicar música";
            return;
        }

        conversationPartner = ChooseConversationPartner();
        humanityAction = conversationPartner != null ? "Buscando un lugar para conversar" : "Paseando durante su tiempo libre";
    }

    bool TickLeisure(float deltaTime)
    {
        if (humanityAction.Contains("arena") || humanityAction.Contains("combates"))
        {
            ClandestineArena currentArena = ClandestineArena.All
                .FirstOrDefault(a => a != null && (a.spectators.Contains(this) || a.fighters.Contains(this)));
            if (currentArena == null || Time.time >= leisureEndsAt)
            {
                if (currentArena != null) { currentArena.RemoveSpectator(this); currentArena.RemoveFighter(this); }
                humanLeisureActive = false; leisureEndsAt = 0f;
                return false;
            }
            if (!MoveTo(currentArena.transform.position, 5f, 3f)) { humanityAction = "Yendo a la arena clandestina"; return true; }
            return true;
        }

        HumanitySystem system = HumanitySystem.Instance;
        float gain = system != null ? system.leisureHappinessGainPerSecond : .55f;
        if (leisureVenue != null)
        {
            if (!MoveTo(leisureVenue.Entrance, 2.5f, 4f))
            {
                humanityAction = leisureVenue.kind == CivicBuildingKind.Teatro ? "Yendo al teatro" : "Yendo a practicar música";
                return true;
            }
            if (leisureEndsAt <= 0f) leisureEndsAt = Time.time + Mathf.Max(5f, leisureGainClock);
            humanityAction = leisureVenue.kind == CivicBuildingKind.Teatro ? "Disfrutando una obra de teatro" : "Practicando música con otras personas";
            float preferenceBonus = (leisureVenue.kind == CivicBuildingKind.Teatro && favoriteLeisureIndex == 0)
                || (leisureVenue.kind == CivicBuildingKind.EscenarioMusical && favoriteLeisureIndex == 1) ? .2f : 0f;
            int companions = All.Count(other => other != null && other != this
                && other.humanLeisureActive && other.leisureVenue == leisureVenue
                && Vector3.Distance(other.transform.position, transform.position) < 12f);
            float groupBonus = Mathf.Min(.35f, companions * .1f);
            ChangeHappiness((gain + preferenceBonus + groupBonus) * deltaTime);
            if (Time.time >= leisureEndsAt)
            {
                humanLeisureActive = false; leisureVenue = null; leisureEndsAt = 0f;
                if (Random.value < .18f) ChangeHappiness(2f);
                return false;
            }
            return true;
        }

        if (conversationPartner != null && conversationPartner != this && conversationPartner.society == society)
        {
            if (!MoveTo(conversationPartner.transform.position, 2.4f, 3.5f))
            {
                humanityAction = "Yendo a conversar con " + conversationPartner.unitName;
                return true;
            }
            if (leisureEndsAt <= 0f) leisureEndsAt = Time.time + Mathf.Max(5f, leisureGainClock);
            humanityAction = "Conversando con " + conversationPartner.unitName;
            float conversationGain = system != null ? system.conversationHappinessGainPerSecond : .35f;
            float preferenceBonus = favoriteLeisureIndex == 2 ? .2f : 0f;
            ChangeHappiness((conversationGain + preferenceBonus) * deltaTime);
            conversationPartner.ChangeHappiness(conversationGain * deltaTime * .5f);
            if (Time.time >= leisureEndsAt) { humanLeisureActive = false; conversationPartner = null; leisureEndsAt = 0f; return false; }
            return true;
        }

        humanityAction = "Paseando y descansando";
        Wander(society.RandomSettlementCenter(), 8f);
        ChangeHappiness(gain * .25f * deltaTime);
        if (leisureEndsAt <= 0f) leisureEndsAt = Time.time + Mathf.Max(5f, leisureGainClock);
        if (Time.time >= leisureEndsAt) { humanLeisureActive = false; leisureEndsAt = 0f; return false; }
        return true;
    }

    public void NotifySleepStarted() { humanityAction = "Durmiendo"; }

    public void NotifySleepFinished()
    {
        HumanitySystem system = HumanitySystem.Instance;
        ChangeHappiness(system != null ? system.sleepHappinessGain : 5f);
        humanityAction = "Descansó y recuperó energía";
    }
}