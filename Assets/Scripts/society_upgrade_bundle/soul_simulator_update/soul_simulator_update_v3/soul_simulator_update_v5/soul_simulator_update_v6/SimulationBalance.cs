using System;
using System.Collections.Generic;
using UnityEngine;

// Todos los valores editables de simulación se exponen en el componente WorldManager.
// Así puedes balancear la partida desde el Inspector sin modificar código.
[Serializable]
public class TraitBalance
{
    public Trait trait;
    public float healthBonus;
    public float damageBonus;
    public float speedBonus;
    public float foodNeedBonus;
    [Tooltip("Daño adicional por cada guerrero aliado, usado por AlmaGuerrera.")]
    public float damagePerWarrior;
    [Tooltip("Multiplicador visual de escala; 1 = tamaño normal.")]
    [Min(.1f)] public float scaleMultiplier = 1f;
    [Tooltip("Horas adicionales de sueño; Dormilon usa +2 por defecto.")]
    public float sleepHoursBonus;
    [Range(.1f, 2f)] public float attackIntervalMultiplier = 1f;
    [Range(.1f, 2f)] public float collectionTimeMultiplier = 1f;
    [Range(.1f, 2f)] public float miningTimeMultiplier = 1f;
    public bool overridesBowMissChance;
    [Range(0f, 1f)] public float bowMissChance = .2f;

    public TraitBalance(Trait trait, float health = 0f, float damage = 0f, float speed = 0f,
        float food = 0f, float attack = 1f, float collection = 1f, float mining = 1f,
        float missChance = -1f, float perWarrior = 0f, float scale = 1f, float sleepHours = 0f)
    {
        this.trait = trait;
        healthBonus = health;
        damageBonus = damage;
        speedBonus = speed;
        foodNeedBonus = food;
        damagePerWarrior = perWarrior;
        scaleMultiplier = scale;
        sleepHoursBonus = sleepHours;
        attackIntervalMultiplier = attack;
        collectionTimeMultiplier = collection;
        miningTimeMultiplier = mining;
        overridesBowMissChance = missChance >= 0f;
        bowMissChance = missChance >= 0f ? missChance : .2f;
    }
}

[Serializable]
public class SimulationBalance
{
    [Header("Estadísticas base")]
    [Min(1f)] public float baseHealth = 530f;
    [Min(0f)] public float mountedHealthBonus = 50f;
    [Min(0f)] public float unarmedDamage = 8f;
    [Min(0f)] public float swordBaseDamage = 16f;
    [Min(0f)] public float bowBaseDamage = 14f;
    [Min(0f)] public float swordDamagePerWeaponTier = 8f;
    [Min(0f)] public float bowDamagePerWeaponTier = 4f;
    [Min(0f)] public float masteryDamagePerLevel = 2f;
    [Min(.05f)] public float meleeAttackInterval = 1f;
    [Min(.05f)] public float bowAttackInterval = 1.5f;
    [Range(.1f, 1f)] public float masteryIntervalAtLevel10 = .5f;
    [Range(0f, 1f)] public float normalBowMissChance = .5f;
    [Range(0f, 1f)] public float masteredBowMissChance = .1f;
    [Range(0f, 1f)] public float nightBowMissPenalty = .2f;
    [Min(1f)] public float secondsPerMasteryLevel = 50f;
    [Range(1f, 20f)] public float masteryMaxLevel = 10f;
    [Min(1f)] public float trainingSecondsForStrong = 500f;

    [Header("Conducta social y conflictos")]
    [Tooltip("Probabilidad de que una interacción cercana termine en discusión.")]
    [Range(0f, 1f)] public float insultBaseChance = .10f;
    [Tooltip("Aumento de discusión cuando la opinión es negativa.")]
    [Range(0f, 1f)] public float quarrelNegativeOpinionBonus = .20f;
    [Tooltip("Aumento de discusión cuando el ciudadano está triste.")]
    [Range(0f, 1f)] public float quarrelLowHappinessBonus = .15f;
    [Tooltip("Aumento de discusión por personalidad abrasiva.")]
    [Range(0f, 1f)] public float quarrelAbrasiveBonus = .20f;
    [Tooltip("Reducción de discusión por personalidad amable.")]
    [Range(0f, 1f)] public float quarrelKindnessReduction = .08f;
    [Tooltip("Probabilidad de responder con golpes después de un insulto.")]
    [Range(0f, 1f)] public float brawlAfterInsultChance = .25f;
    [Tooltip("Multiplicador de la probabilidad de pelea para personalidades abrasivas.")]
    [Range(0f, 3f)] public float abrasiveBrawlMultiplier = 2f;
    [Tooltip("Probabilidad de que una persona celosa se pelee con la tercera persona al descubrir una infidelidad.")]
    [Range(0f, 1f)] public float jealousBrawlChance = .75f;
    [Tooltip("Probabilidad de romper una relación cuando la opinión cae por debajo de -10.")]
    [Range(0f, 1f)] public float breakupChanceWhenOpinionLow = .15f;
    [Tooltip("Probabilidad de ruptura al descubrir una infidelidad para una personalidad celosa.")]
    [Range(0f, 1f)] public float jealousBreakupChanceOnInfidelity = .90f;
    [Tooltip("Probabilidad de ruptura al descubrir una infidelidad para otras personalidades.")]
    [Range(0f, 1f)] public float breakupChanceOnInfidelity = .50f;
    [Tooltip("Probabilidad de coquetear al interactuar con alguien compatible.")]
    [Range(0f, 1f)] public float flirtChance = .20f;
    [Tooltip("Probabilidad de coquetear para una personalidad coqueta.")]
    [Range(0f, 1f)] public float flirtChanceWhenFlirty = .50f;

    [Header("Criminalidad y asesinatos")]
    [Tooltip("Un ciudadano por debajo de este ánimo puede intentar cometer un delito.")]
    [Range(0f, 100f)] public float crimeHappinessThreshold = 35f;
    [Tooltip("Probabilidad de intentar cometer un delito en cada revisión cívica, si está descontento.")]
    [Range(0f, 1f)] public float crimeAttemptChancePerCheck = .04f;
    [Tooltip("Opinión máxima hacia una víctima para considerarla objetivo de venganza/asesinato.")]
    [Range(-100f, 0f)] public float assassinationOpinionThreshold = -40f;
    [Tooltip("Probabilidad de asesinar al objetivo cuando se intenta un delito y existe un enemigo personal.")]
    [Range(0f, 1f)] public float assassinationChanceWhenGrudgeTargetExists = 1f;
    [Tooltip("Probabilidad de ejecutar al criminal cuando la sociedad tiene guerreros.")]
    [Range(0f, 1f)] public float criminalExecutionChance = .60f;

    [Header("Ritmo del mundo y vida social")]
    [Min(5f)] public float secondsPerGameHour = 20f;
    [Min(1f)] public float socialWalkDuration = 22f;
    [Min(0f)] public float socialWalkChance = .18f;
    [Min(0f)] public float romanticWalkChance = .45f;

    [Header("Infancia, cansancio y reproducción")]
    [Min(10f)] public float childDurationSeconds = 240f;
    [Range(.1f, .9f)] public float childScaleMultiplier = .55f;
    [Range(0f, 100f)] public float wakeEnergyThreshold = 85f;
    [Range(.1f, 1f)] public float resilientFatigueMultiplier = .7f;
    [Range(.1f, 2f)] public float workerFatigueMultiplier = .75f;
    [Range(1f, 3f)] public float lazyFatigueMultiplier = 1.4f;
    [Min(1)] public int naturalCaveCount = 14;
    [Range(.1f, .9f)] public float childPerformanceMultiplier = .5f;
    [Range(0f, 100f)] public float initialEnergy = 100f;
    [Range(0f, 10f)] public float naturalFatiguePerSecond = .035f;
    [Range(0f, 10f)] public float workFatiguePerSecond = .11f;
    [Range(0f, 10f)] public float combatFatiguePerSecond = .18f;
    [Range(0f, 10f)] public float restingRecoveryPerSecond = .55f;
    [Range(1f, 99f)] public float lowEnergyThreshold = 40f;
    [Range(0f, 1f)] public float exhaustedPerformanceMultiplier = .55f;
    [Range(0f, 100f)] public float forcedRestThreshold = 12f;
    [Min(1f)] public float birthCheckInterval = 120f;
    [Range(0f, 1f)] public float birthChancePerCheck = .25f;
    [Min(0f)] public float natureHealingPerSecond = 1f;

    [Header("Trabajo, minería y economía")]
    [Min(.1f)] public float collectionSeconds = 5f;
    [Min(.1f)] public float miningSeconds = 10f;
    [Min(.1f)] public float maxSecondsOnMiningNode = 45f;
    [Range(0f, 1f)] public float productionGoldFraction = .5f;
    [Min(0f)] public float goldPerEnemyHp100 = 20f;
    [Range(.1f, .5f)] public float capitalistTaxMin = .1f;
    [Range(.1f, .5f)] public float capitalistTaxMax = .25f;
    [Range(.1f, .5f)] public float democraticTaxMin = .2f;
    [Range(.1f, .5f)] public float democraticTaxMax = .35f;
    [Range(.1f, .5f)] public float socialistTaxMin = .3f;
    [Range(.1f, .5f)] public float socialistTaxMax = .5f;
    [Range(5, 40)] public int minerSharePercent = 20;
    [Min(5)] public int minimumPermanentMiners = 5;
    [Min(0)] public int startingHouses = 8;
    [Min(0f)] public float startingHouseSpacing = 4f;
    [Min(1f)] public float stoneMinedForMinerLevel1 = 25f;
    [Min(1f)] public float ironMinedForMinerLevel2 = 40f;
    [Min(0)] public int houseLevel1Cost = 50;
    [Min(0)] public int houseLevel2Cost = 100;
    [Min(0)] public int houseLevel3Cost = 150;
    [Min(0)] public int houseLevel4Cost = 200;
    [Min(0f)] public float housingMarketCheckSeconds = 15f;
    [Min(0f)] public float stateHouseBuildBaseGold = 50f;
    [Min(0f)] public float familyHousePurchaseBaseGold = 100f;
    [Min(0f)] public float housePriceStepGold = 50f;
    [Min(0f)] public float familyHouseUpgradePayment = 50f;
    [Header("Hospitales y médicos")]
    [Min(0f)] public float smallHospitalCost = 200f;
    [Min(0f)] public float largeHospitalUpgradeCost = 600f;
    [Min(1f)] public float medicHealRate = 1f;
    [Min(1f)] public float fastHandsHealRate = 2.5f;
    [Range(5, 40)] public int patientsPerDoctor = 5;
    [Min(1f)] public float woundHalveInterval = 1f;
    [Header("Migración y rebeliones")]
    [Tooltip("Si se desactiva, ningún grupo podrá separarse para fundar un reino rebelde.")]
    public bool enableRebellions = true;
    [Min(8)] public int minimumRebellionMembers = 8;
    [Tooltip("Tiempo mínimo que una persona debe esperar antes de volver a emigrar.")]
    [Min(0f)] public float emigrationCooldownSeconds = 600f;

    [Header("Preparación, diplomacia y guerra")]
    [Min(0f)] public float preparationSecondsToReady = 300f;
    [Min(0f)] public float minimumPreparationSeconds = 600f;
    [Min(1000f)] public float minimumWarCooldownSeconds = 1000f;
    [Range(0f, 1f)] public float peaceAcceptanceChance = .5f;
    [Min(1f)] public float initialWarDelayMin = 600f;
    [Min(1f)] public float initialWarDelayMax = 900f;
    [Min(1f)] public float warDecisionIntervalSeconds = 180f;

    [Header("Árbol, escudos, armaduras y defensas")]
    public float skillChoiceSeconds = 30f;
    public float ranchMeatPerSecond = 5f, radiusPerConquest = 15f, radiusByGoldShare = 30f, radiusPerSkill = 3f;
    public float shieldReduction = .1f, shieldPerTier = .05f, armorReduction = .1f, armorPerTier = .05f;
    public float wallCost = 20f, cannonCost = 100f, strongWallCost = 60f;
    public float wallHealth = 2000f, strongWallHealth = 4000f, cannonHealth = 400f;
    public float cannonDamage = 60f, cannonRange = 18f, cannonInterval = 5f;

    [Header("Anatomía y ánimo")]
    public float moodDecayPerSecond = .08f, headChance = .1f, headChancePerMastery = .03f;
    public float bleedDamagePerSecond = .15f, bleedMoodTick = 5f;
    [Header("Cortes, Amputaciones y Contusiones")]
    [Range(0f, 1f)] public float baseLightCutChance = .2f;      // Diferencia de tier 1
    [Range(0f, 1f)] public float baseNormalCutChance = .35f;    // Diferencia de tier 2
    [Range(0f, 1f)] public float baseHeavyCutChance = .55f;     // Diferencia de tier 3
    [Range(0f, 1f)] public float baseAmputationChance = .75f;   // Diferencia de tier 4+
    [Range(0f, 1f)] public float equalTierCutChance = .1f;      // Mismo tier (ej. diamante vs diamante)
    [Range(0f, 1f)] public float secondaryWoundChance = .35f;   // Chance de herida leve si falla el corte fuerte
    [Range(0f, 1f)] public float baseBluntChance = .5f;         // Base para golpes contundentes
    [Range(0f, 1f)] public float armorBluntBonus = .3f;         // Bonus de armadura para volverlo contundente
    [Range(0f, 1f)] public float shieldBluntBonus = .2f;        // Bonus de escudo

    [Header("Reacción a heridas y traits nuevos")]
    [Range(0f, 1f)] public float fightToDeathChance = .7f;
    public float bloodFuryPerSeverity = .1f;
    [Header("Combate y refugio")]
    [Min(1f)] public float maxHidingSecondsBeforeRaze = 20f; // Tiempo que un soldado puede esconderse antes de que destruyan su casa


    [Header("Comida por recolección (nivel 0 de Farmeo)")]
    public float berryYield = 10f, cropYield = 10f, breadYield = 10f, ranchYield = 10f, fishYield = 10f, portFishBonus = 5f;
    public float[] farmLevelMultiplier = { 1f, 2f, 3.5f, 4f };

    public float LevelMultiplier(int level) => farmLevelMultiplier == null || farmLevelMultiplier.Length == 0
        ? Climate.FoodFactor : Climate.FoodFactor * farmLevelMultiplier[Mathf.Clamp(level, 0, farmLevelMultiplier.Length - 1)];

    public float Yield(StructureKind kind, int level) => LevelMultiplier(level)
        * (kind == StructureKind.Corral ? ranchYield : kind == StructureKind.PuestoPesca ? fishYield : cropYield);

    [Header("Sistema de Fallo y Combate")]
    [Range(0f, 1f)] public float baseMeleeMissChance = .3f; // 30% base espada
    [Range(0f, 1f)] public float masteredMeleeMissChance = .1f; // 10% con maestría
    [Range(0f, 1f)] public float maxSpeedMissPenalty = .3f; // +30% si el rival es muy rápido
    [Range(0f, 1f)] public float largeUnitMissPenalty = .1f; // +10% unidades grandes
    [Range(0f, 1f)] public float titanMissPenalty = .2f; // +20% titanes
    [Range(0f, 1f)] public float woundedFleeSpeedBonus = .3f; // 30% más velocidad al huir herido

    [Header("Crisis mentales")]
    [Range(0f, 100f)] public float breakMoodThreshold = 20f;
    [Range(0f, 1f)] public float breakChance = .1f; // cada 10 s con el ánimo bajo
    public float catatonicDaysMin = 2f, catatonicDaysMax = 4f, furyDays = 1f;

    [Header("Construcciones, zombies y arena")]
    public float minBuildingGap = 4f, gridSpacing = 15f, zombieTurnSeconds = 20f, arenaTrainingSeconds = 30f;
    public int zombiesPerNight = 2;

    [Header("Salud por partes")]
    public float painDownThreshold = 60f;

    [Header("Rasgos: modifica cada efecto aquí")]
    public List<TraitBalance> traits = new List<TraitBalance>
    {
        new TraitBalance(Trait.Fuerte, 100f, 20f),
        new TraitBalance(Trait.Lerdo, -20f, -20f, -2f, attack: 1.25f, collection: 1.25f, mining: 1.25f),
        new TraitBalance(Trait.Manco, attack: 2f, collection: 2f, mining: 2f),
        new TraitBalance(Trait.Sanguinario),
        new TraitBalance(Trait.Debil, -50f, -10f),
        new TraitBalance(Trait.Rapido, 0f, 0f, 5f),
        new TraitBalance(Trait.Lento, 0f, 0f, -3f),
        new TraitBalance(Trait.Gloton, 0f, 0f, 0f, 2f),
        new TraitBalance(Trait.Desganado, 0f, 0f, 0f, -.5f),
        new TraitBalance(Trait.AlmaGuerrera, perWarrior: .1f),
        new TraitBalance(Trait.Grande, 50f, 10f, scale: 2f),
        new TraitBalance(Trait.Titan, 200f, 30f, scale: 4f),
        new TraitBalance(Trait.Lisiado, -10f, -5f),
        new TraitBalance(Trait.OjoDeHalcon, missChance: .2f),
        new TraitBalance(Trait.Dormilon, sleepHours: 2f),
        new TraitBalance(Trait.Insomnio),
        new TraitBalance(Trait.ManosVeloces, attack: .75f, collection: .5f, mining: .5f),
        new TraitBalance(Trait.Agricultor, collection: .75f),
        new TraitBalance(Trait.Ganadero, collection: .75f),
        new TraitBalance(Trait.Pescador, collection: .75f),
        new TraitBalance(Trait.Pacifista),
        new TraitBalance(Trait.AmanteNaturaleza),
        new TraitBalance(Trait.Resistente),
        new TraitBalance(Trait.Trabajador),
        new TraitBalance(Trait.Perezoso),
        new TraitBalance(Trait.Noctambulo),
        new TraitBalance(Trait.Sociable),
        new TraitBalance(Trait.Solitario)
    };

    public TraitBalance GetTrait(Trait trait)
    {
        if (traits != null)
        {
            for (int i = 0; i < traits.Count; i++)
                if (traits[i] != null && traits[i].trait == trait) return traits[i];
        }
        return new TraitBalance(trait);
    }
}