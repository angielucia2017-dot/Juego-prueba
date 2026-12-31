using System.Collections.Generic;
using UnityEngine;

// kind: 0 muro, 1 cañón, 2 muro fuerte
public class Defense : MonoBehaviour
{
    public static readonly List<Defense> All = new List<Defense>();
    public Society owner;
    public int kind;
    float nextShot;

    public static void Create(Society society, int kind, Vector3 position)
    {
        var go = new GameObject(kind == 1 ? "Cañón" : kind == 3 ? "Molino" : kind == 4 ? "Puerto" : "Muro");
        go.transform.position = position;
        go.transform.rotation = Quaternion.LookRotation(society.center - position);
        var defense = go.AddComponent<Defense>();
        defense.owner = society;
        defense.kind = kind;
        if (kind == 3)
        {
            WorldManager.Part(go.transform, PrimitiveType.Cylinder, new Vector3(0f, 2.5f, 0f), new Vector3(3.5f, 2.5f, 3.5f), new Color(.85f, .8f, .65f));
            WorldManager.Part(go.transform, PrimitiveType.Cube, new Vector3(0f, 4f, 2f), new Vector3(6f, .5f, .2f), society.color);
            WorldManager.Part(go.transform, PrimitiveType.Cube, new Vector3(0f, 4f, 2f), new Vector3(.5f, 6f, .2f), society.color);
        }
        else if (kind == 4)
            WorldManager.Part(go.transform, PrimitiveType.Cube, new Vector3(0f, .3f, -4f), new Vector3(3f, .3f, 10f), new Color(.45f, .3f, .15f));
        else if (kind == 1)
        {
            WorldManager.Part(go.transform, PrimitiveType.Cube, new Vector3(0f, .5f, 0f), new Vector3(1.6f, 1f, 1.6f), society.color);
            WorldManager.Part(go.transform, PrimitiveType.Cube, new Vector3(0f, 1.3f, -.8f), new Vector3(.6f, .6f, 2.2f), Color.black);
        }
        else
            WorldManager.Part(go.transform, PrimitiveType.Cube, new Vector3(0f, kind == 2 ? 1.6f : 1f, 0f),
                new Vector3(6f, kind == 2 ? 3.2f : 2f, kind == 2 ? 1.4f : .8f), kind == 2 ? new Color(.35f, .35f, .4f) : new Color(.6f, .55f, .45f));
        SimulationBalance b = WorldManager.Balance;
        go.AddComponent<StructureHealth>().Initialize(society, kind == 1 ? b.cannonHealth : kind == 2 ? b.strongWallHealth : b.wallHealth);
        All.Add(defense);
    }

    public void Transfer(Society newOwner)
    {
        owner.UnregisterStructure(gameObject, false);
        owner = newOwner;
        owner.RegisterStructure(gameObject, false);
        GetComponent<StructureHealth>().TransferOwner(owner);
    }

    public static float WallBonus(Unit unit)
    {
        float best = 0f;
        foreach (Defense d in All)
            if (d.owner == unit.society && (d.kind == 0 || d.kind == 2) && Vector3.Distance(d.transform.position, unit.transform.position) < 5f)
                best = Mathf.Max(best, d.kind == 2 ? .25f : .1f);
        return best;
    }

    void Update()
    {
        if (kind != 1 || owner == null || Time.time < nextShot) return;
        SimulationBalance b = WorldManager.Balance;
        foreach (Unit u in Unit.All)
        {
            if (u.role != Role.Guerrero || u.IsProtected || u.society == null || !owner.enemies.ContainsKey(u.society)
                || Vector3.Distance(u.transform.position, transform.position) > b.cannonRange) continue;
            nextShot = Time.time + b.cannonInterval;
            LineRenderer shot = WorldManager.Line(Color.black, .5f);
            shot.SetPosition(0, transform.position + Vector3.up * 1.3f);
            shot.SetPosition(1, u.transform.position + Vector3.up);
            Destroy(shot.gameObject, .15f);
            u.TakeDamage(b.cannonDamage, owner);
            return;
        }
    }

    void OnDestroy()
    {
        All.Remove(this);
        if (owner != null) owner.UnregisterStructure(gameObject, false);
    }
}
