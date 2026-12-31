using UnityEngine;

// Salud por partes. La vida total se reparte en proporción, así cualquier bono se distribuye solo.
public partial class Unit
{
    // cabeza, torso, brazo izq., brazo der., pierna izq., pierna der.
    static readonly float[] PartWeight = { 100f, 150f, 60f, 60f, 80f, 80f };
    const float TotalWeight = 530f;

    readonly float[] health = { 1f, 1f, 1f, 1f, 1f, 1f }; // fracción 0-1 de cada parte
    float blood = 1f;
    bool downed;

    // Cambia el antiguo valor por defecto (100) guardado en el Inspector.
    [RuntimeInitializeOnLoadMethod]
    static void UpgradeBaseHealth()
    {
        if (WorldManager.Balance.baseHealth == 100f) WorldManager.Balance.baseHealth = TotalWeight;
    }

    float PartScale(int part) => PartWeight[part] / TotalWeight * Mathf.Max(.1f, 1f - scars[part] * .1f);
    public float EffectivePartMaxHp(int part) => MaxHp * PartScale(part);
    public float PartHp(int part) => health[part] * EffectivePartMaxHp(part);

    // "hp" sigue existiendo para el resto del juego: suma de las partes, limitada por la sangre.
    public float hp
    {
        get
        {
            float sum = 0f;
            for (int i = 0; i < 6; i++) sum += health[i] * PartScale(i);
            return MaxHp * Mathf.Min(sum, blood);
        }
        set
        {
            float max = MaxHp, current = hp, delta = value - current;
            if (delta < 0f) { blood = Mathf.Max(0f, value / max); return; } // sangrado, hambre, enfermedad
            if (delta <= 0f) return;
            blood = Mathf.Min(1f, blood + delta / max);
            float missing = 0f;
            for (int i = 0; i < 6; i++)
                if (!lostPart[i]) missing += (1f - health[i]) * max * PartScale(i);
            if (missing <= 0f) return;
            float share = Mathf.Min(1f, delta / missing);
            for (int i = 0; i < 6; i++)
                if (!lostPart[i]) health[i] += (1f - health[i]) * share;
        }
    }

    public bool Dead => health[0] <= 0f || health[1] <= 0f || blood <= 0f;
    public void DamagePart(int part, float amount) =>
        health[part] = Mathf.Max(0f, health[part] - amount / EffectivePartMaxHp(part));

    public void Stabilize()
    {
        health[0] = Mathf.Max(health[0], .35f);
        health[1] = Mathf.Max(health[1], .35f);
        blood = Mathf.Max(blood, .5f);
    }

    public float BloodPercent => blood * 100f;
    public float PainPercent
    {
        get
        {
            float damage = 0f;
            for (int i = 0; i < 6; i++) damage += (1f - health[i]) * PartWeight[i] / TotalWeight;
            return Mathf.Min(100f, damage * 100f + wounds.Count * 8f);
        }
    }

    // Capacidades: los brazos afectan el ataque y la cabeza la puntería.
    public float Manipulation => Mathf.Lerp(.5f, 1f, (health[2] + health[3]) * .5f);
    public float HeadPenalty => (1f - health[0]) * .3f;
    public bool Downed => downed;

    // Con demasiado dolor la persona cae y no puede actuar.
    bool DownedRoutine()
    {
        float limit = WorldManager.Balance.painDownThreshold + (Has(Trait.Sanguinario) ? 20f : 0f);
        float pain = PainPercent;
        if (!downed && pain >= limit)
        {
            downed = true;
            PlayerTools.Log(unitName + " cayó incapacitado por el dolor");
        }
        else if (downed && pain < limit - 10f)
        {
            downed = false;
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        }
        if (downed) transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 90f);
        return downed;
    }
}
