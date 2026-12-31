using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum Trait
{
    Fuerte, Debil, Rapido, Lento, Gloton, Desganado,
    AlmaGuerrera, Grande, Titan, Lisiado,
    OjoDeHalcon, Dormilon, Insomnio,
    ManosVeloces, Agricultor, Ganadero, Pescador, Lerdo, Manco, Sanguinario, Sabio,
    Pacifista, AmanteNaturaleza, Resistente, Trabajador, Perezoso, Noctambulo, Sociable, Solitario
}

public partial class Unit
{
    static readonly string[] Names = ("Alvaro Bruno Carla Diego Elena Fabio Gala Hugo Ines Julio Karina Leo Mara Nico Olga Pablo Quim Rosa Saul Tania " +
        "Ulises Vera Waldo Ximena Yago Zoe Amaru Brisa Ciro Dalia Efrain Flor Gael Hilda Ivan Jazmin Kusi Lucio Milagros Nayra " +
        "Omar Paula Renato Sayri Tomas Urpi Valentin Wayra Yesenia Zenon").Split(' ');

    static readonly Trait[] NaturalTraits =
    {
        Trait.Debil, Trait.Rapido, Trait.Lento, Trait.Gloton, Trait.Desganado,
        Trait.AlmaGuerrera, Trait.Grande, Trait.Titan, Trait.OjoDeHalcon,
        Trait.Dormilon, Trait.Insomnio, Trait.ManosVeloces,
        Trait.Agricultor, Trait.Ganadero, Trait.Pescador
    };

    public string unitName;
    public readonly HashSet<Trait> traits = new HashSet<Trait>();

    public Vector3 Middle => transform.position + Vector3.up * 1.2f * transform.localScale.x;
    public float Hp => hp;
    public bool IsSleeping { get; protected set; }
    public bool IsInsomniac => Has(Trait.Insomnio);

    bool Has(Trait trait) => traits.Contains(trait);
    public bool HasTrait(Trait trait) => Has(trait);

    TraitBalance TraitSettings(Trait trait) => WorldManager.Balance.GetTrait(trait);

    public float MaxHp
    {
        get
        {
            if (customMaxHp >= 0f) return Mathf.Max(10f, customMaxHp) * PerformanceMultiplier * ChildHealthVariation;
            float value = WorldManager.Balance.baseHealth + (mounted ? WorldManager.Balance.mountedHealthBonus : 0f);
            foreach (Trait trait in traits) value += TraitSettings(trait).healthBonus;
            return Mathf.Max(10f, value) * PerformanceMultiplier * ChildHealthVariation;
        }
    }

    public float SpeedBonus => (customSpeedBonus > -900f ? customSpeedBonus : traits.Sum(trait => TraitSettings(trait).speedBonus));
    public float FoodNeed => (customFoodNeed >= 0f ? customFoodNeed : Mathf.Max(.1f, 1f + traits.Sum(trait => TraitSettings(trait).foodNeedBonus))) * ChildHungerVariation;

    // Cada 50 segundos de práctica de un arma concede un nivel de maestría.
    public float SwordMastery => Mathf.Clamp(swordTrainingSeconds / Mathf.Max(1f, WorldManager.Balance.secondsPerMasteryLevel), 0f, WorldManager.Balance.masteryMaxLevel);
    public float BowMastery => Mathf.Clamp(bowTrainingSeconds / Mathf.Max(1f, WorldManager.Balance.secondsPerMasteryLevel), 0f, WorldManager.Balance.masteryMaxLevel);
    public float TotalTrainingSeconds => swordTrainingSeconds + bowTrainingSeconds;

    public float BowMissChance
    {
        get
        {
            SimulationBalance balance = WorldManager.Balance;
            float baseChance = balance.normalBowMissChance;
            if (Has(Trait.OjoDeHalcon))
            {
                TraitBalance eyeSettings = TraitSettings(Trait.OjoDeHalcon);
                if (eyeSettings.overridesBowMissChance) baseChance = eyeSettings.bowMissChance;
            }
            float masteryFactor = BowMastery / Mathf.Max(1f, balance.masteryMaxLevel);
            float trainedChance = Mathf.Lerp(baseChance, balance.masteredBowMissChance, masteryFactor);
            return Mathf.Clamp(trainedChance + (DayNight.Night ? balance.nightBowMissPenalty : 0f), 0f, .95f);
        }
    }

    public float AttackInterval(bool shoot)
    {
        SimulationBalance balance = WorldManager.Balance;
        float mastery = shoot ? BowMastery : SwordMastery;
        float baseInterval = shoot ? balance.bowAttackInterval : balance.meleeAttackInterval;
        float customMultiplier = shoot ? customBowAttackIntervalMultiplier : customMeleeAttackIntervalMultiplier;
        float result;
        if (customMultiplier >= 0f)
            result = baseInterval * customMultiplier;
        else
        {
            result = baseInterval * Mathf.Lerp(1f, balance.masteryIntervalAtLevel10, mastery / Mathf.Max(1f, balance.masteryMaxLevel));
            foreach (Trait trait in traits) result *= TraitSettings(trait).attackIntervalMultiplier;
        }
        return Mathf.Max(.05f, result / Mathf.Max(.5f, PerformanceMultiplier));
    }

    public float Damage(bool shoot)
    {
        SimulationBalance balance = WorldManager.Balance;
        bool customDamage = shoot ? customBowDamage >= 0f : customSwordDamage >= 0f;
        float damage;
        if (shoot)
            damage = customDamage ? customBowDamage : balance.bowBaseDamage + weaponTier * balance.bowDamagePerWeaponTier;
        else
            damage = customDamage ? customSwordDamage : (sword ? balance.swordBaseDamage + weaponTier * balance.swordDamagePerWeaponTier : balance.unarmedDamage);

        if (!customDamage)
        {
            damage += (shoot ? BowMastery : (sword ? SwordMastery : 0f)) * balance.masteryDamagePerLevel;
            foreach (Trait trait in traits) damage += TraitSettings(trait).damageBonus;
            if (Has(Trait.AlmaGuerrera) && society != null)
                damage += TraitSettings(Trait.AlmaGuerrera).damagePerWarrior * society.Warriors;
        }
        return Mathf.Max(1f, damage * PerformanceMultiplier * ChildDamageVariation);
    }

    public string ToolsText => role == Role.Granjero ? "Azada" :
        role == Role.Minero ? "Pico" :
        role == Role.Gobierno ? "Corona" :
        role != Role.Guerrero || !armed ? "Ninguna" :
        string.Join(", ", new[]
        {
            sword ? WeaponName(weaponTier) : null,
            shield ? "Escudo" : null,
            bow ? "Arco" : null,
            mounted ? "Caballo" : null
        }.Where(value => value != null));

    public string MasteryText => $"Espada {SwordMastery:0.0}/{WorldManager.Balance.masteryMaxLevel:0} | Arco {BowMastery:0.0}/{WorldManager.Balance.masteryMaxLevel:0}";

    string WeaponName(int tier)
    {
        switch (tier)
        {
            case 1: return "Espada de piedra";
            case 2: return "Espada de hierro";
            case 3: return "Espada de diamante";
            default: return "Espada de madera";
        }
    }

    public void ToggleTrait(Trait trait)
    {
        float before = MaxHp;
        if (!traits.Remove(trait))
        {
            if (trait == Trait.Fuerte) traits.Remove(Trait.Debil);
            if (trait == Trait.Debil) traits.Remove(Trait.Fuerte);
            if (trait == Trait.Rapido) traits.Remove(Trait.Lento);
            if (trait == Trait.Lento) traits.Remove(Trait.Rapido);
            if (trait == Trait.Gloton) traits.Remove(Trait.Desganado);
            if (trait == Trait.Desganado) traits.Remove(Trait.Gloton);
            if (trait == Trait.Grande) traits.Remove(Trait.Titan);
            if (trait == Trait.Titan) traits.Remove(Trait.Grande);
            if (trait == Trait.Dormilon) traits.Remove(Trait.Insomnio);
            if (trait == Trait.Insomnio) traits.Remove(Trait.Dormilon);
            traits.Add(trait);
        }
        hp = Mathf.Clamp(hp + MaxHp - before, 1f, MaxHp);
        float scale = Has(Trait.Titan) ? TraitSettings(Trait.Titan).scaleMultiplier :
            Has(Trait.Grande) ? TraitSettings(Trait.Grande).scaleMultiplier : 1f;
        transform.localScale = Vector3.one * scale;
    }

    void Init()
    {
        unitName = Names[Random.Range(0, Names.Length)];
        GenerateNaturalTraits();
        hp = MaxHp;
        InitializeHumanProfile();
    }

    bool Clash(Trait trait, Trait a, Trait b) => (trait == a && Has(b)) || (trait == b && Has(a));
}