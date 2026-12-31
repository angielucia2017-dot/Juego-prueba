using UnityEngine;

// Vida compartida por casas, parcelas, corrales, puestos de pesca y árboles.
public class StructureHealth : MonoBehaviour
{
    Society owner;
    float hp;
    float maxHp;

    public void Initialize(Society society, float maximumHealth)
    {
        owner = society;
        maxHp = maximumHealth;
        hp = maxHp;
        if (owner != null) owner.RegisterStructure(gameObject, GetComponent<ProductionStructure>()?.kind == StructureKind.Casa);
    }

    public void ResetHealth(float maximumHealth)
    {
        maxHp = maximumHealth;
        hp = maxHp;
    }

    public void TransferOwner(Society newOwner)
    {
        owner = newOwner;
    }

    public void TakeDamage(float damage, Society attacker)
    {
        if (damage <= 0f) return;
        if (owner != null) owner.RaiseAlarm(attacker);
        hp -= damage;
        if (hp > 0f) return;
        if (owner != null) owner.NotifyStructureDestroyed(transform.position);

        ResourceNode resource = GetComponent<ResourceNode>();
        if (resource != null && resource.IsTree)
        {
            resource.DepleteTree();
            return;
        }

        ProductionStructure production = GetComponent<ProductionStructure>();
        if (production != null)
        {
            production.DestroyByEnemy();
            return;
        }

        if (owner != null) owner.UnregisterStructure(gameObject, false);
        Destroy(gameObject);
    }
}