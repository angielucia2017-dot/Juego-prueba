using System.Collections.Generic;
using UnityEngine;

// Sistemas transversales: crecimiento, energía, reproducción y cuevas naturales.
public partial class Unit
{
    float energy = -1f;
    public float Energy
    {
        get
        {
            if (energy < 0f) energy = WorldManager.Balance.initialEnergy;
            return energy;
        }
    }

    float childHealthVariation = 1f, childDamageVariation = 1f, childSpeedVariation = 1f, childHungerVariation = 1f, childResistanceVariation = 1f;
    public float ChildHealthVariation => childHealthVariation;
    public float ChildDamageVariation => childDamageVariation;
    public float ChildSpeedVariation => childSpeedVariation;
    public float ChildHungerVariation => childHungerVariation;
    public float ChildResistanceVariation => childResistanceVariation;
    public void InitializeChildVariations()
    {
        if (!HasParents) return;
        childHealthVariation = Random.Range(.75f, 1.25f);
        childDamageVariation = Random.Range(.75f, 1.25f);
        childSpeedVariation = Random.Range(.75f, 1.25f);
        childHungerVariation = Random.Range(.75f, 1.25f);
        childResistanceVariation = Random.Range(.75f, 1.25f);
    }
    public float LifeVisualScale => IsChild
        ? Mathf.Lerp(WorldManager.Balance.childScaleMultiplier, 1f, AgeProgress) : 1f;

    bool LifeSystemsRoutine()
    {
        SimulationBalance b = WorldManager.Balance;
        if (energy < 0f) energy = b.initialEnergy;

        bool atWar = society != null && (society.enemies.Count > 0 || society.razeTarget != null || society.prey != null);
        if (HasTrait(Trait.AmanteNaturaleza))
            hp = Mathf.Min(MaxHp, hp + b.natureHealingPerSecond * Time.deltaTime);

        float drain = b.naturalFatiguePerSecond;
        bool working = role == Role.Granjero || role == Role.Minero || role == Role.Medico;
        if (working) drain += b.workFatiguePerSecond;
        if (role == Role.Guerrero && atWar) drain += b.combatFatiguePerSecond;
        if (HasTrait(Trait.Resistente)) drain *= b.resilientFatigueMultiplier;
        if (HasTrait(Trait.Trabajador)) drain *= b.workerFatigueMultiplier;
        if (HasTrait(Trait.Perezoso)) drain *= b.lazyFatigueMultiplier;

        if (IsSleeping)
        {
            energy = Mathf.Min(100f, energy + b.restingRecoveryPerSecond * Time.deltaTime);
            if (energy >= b.wakeEnergyThreshold) { IsSleeping = false; movingHome = false; }
            return true;
        }
        energy = Mathf.Max(0f, energy - drain * Time.deltaTime);

        if (!atWar && !HasTrait(Trait.Insomnio) && energy <= b.forcedRestThreshold)
        {
            training = false;
            upgradeMiner = null;
            if (society != null && society.houses.Count > 0)
            {
                if (!movingHome) { sleepHome = society.GetHomePosition(this); movingHome = true; }
                if (MoveTo(sleepHome, 1.8f, 5f)) { IsSleeping = true; movingHome = false; }
            }
            else
            {
                energy = Mathf.Min(100f, energy + b.restingRecoveryPerSecond * Time.deltaTime);
                Wander(transform.position, 3f);
            }
            return true;
        }
        return false;
    }


}

public class NaturalCave : MonoBehaviour
{
    public static readonly List<NaturalCave> All = new List<NaturalCave>();

    public static void Generate(int count, float worldHalf)
    {
        All.Clear();
        for (int i = 0; i < count; i++)
        {
            Vector2 point = Random.insideUnitCircle * (worldHalf * .82f);
            Vector3 position = new Vector3(point.x, 0f, point.y);
            GameObject root = new GameObject("Cueva natural " + (i + 1));
            root.transform.position = position;
            NaturalCave cave = root.AddComponent<NaturalCave>();
            All.Add(cave);

            WorldManager.Part(root.transform, PrimitiveType.Cylinder, new Vector3(0f, .08f, 0f),
                new Vector3(8f, .12f, 7f), new Color(.2f, .19f, .17f));
            WorldManager.Part(root.transform, PrimitiveType.Sphere, new Vector3(0f, 1.2f, 0f),
                new Vector3(5f, 2.4f, 4f), new Color(.12f, .11f, .1f));
            WorldManager.Part(root.transform, PrimitiveType.Cube, new Vector3(0f, .7f, 2.05f),
                new Vector3(2.5f, 1.4f, .25f), Color.black);

            int deposits = Random.Range(3, 6);
            for (int d = 0; d < deposits; d++)
            {
                Vector2 local = Random.insideUnitCircle * 3.8f;
                Kind mineral = Random.value < .58f ? Kind.Piedra : Random.value < .78f ? Kind.Hierro : Kind.Diamante;
                ResourceNode deposit = ResourceNode.Create(position + new Vector3(local.x, 0f, local.y), mineral);
                deposit.MarkAsCaveDeposit();
            }
        }
    }
}
