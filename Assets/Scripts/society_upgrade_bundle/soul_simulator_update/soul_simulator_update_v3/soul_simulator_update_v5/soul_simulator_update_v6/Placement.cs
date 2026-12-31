using System.Collections.Generic;
using UnityEngine;

// Separación mínima de 4 entre construcciones y 3 estilos de urbanismo por reino.
public static class Placement
{
    public enum Layout { Cuadricula, Barrios, Aleatorio }
    class Town { public Layout layout; public readonly List<Vector3> districts = new List<Vector3>(); }
    static readonly Dictionary<Society, Town> towns = new Dictionary<Society, Town>();

    public static float Size(StructureKind kind) => kind == StructureKind.Corral ? 5.2f : kind == StructureKind.PuestoPesca ? 2.8f : 4.5f;

    static bool Near(Component c, float otherSize, Vector3 p, float size) =>
        c != null && Vector3.Distance(c.transform.position, p) < size + otherSize + WorldManager.Balance.minBuildingGap;

    public static bool IsFree(float size, Vector3 p)
    {
        if (Mathf.Abs(p.x) > WorldManager.Half - 8f || Mathf.Abs(p.z) > WorldManager.Half - 8f || Water.Contains(p, size)) return false;
        foreach (var s in ProductionStructure.All) if (s != null && Near(s, Size(s.kind), p, size)) return false;
        foreach (var c in CivicBuilding.All) if (Near(c, 4.5f, p, size)) return false;
        foreach (var h in Hospital.All) if (Near(h, h.size == HospitalSize.Grande ? 6f : 3.5f, p, size)) return false;
        foreach (var a in ClandestineArena.All) if (Near(a, 5f, p, size)) return false;
        foreach (var f in Bonfire.All) if (Near(f, 1.5f, p, size)) return false;
        if (Battlefield.IsRiver(p, size)) return false;
        foreach (var b in Building.All) if (Near(b, 3.5f, p, size)) return false;
        foreach (var d in Defense.All) if (Near(d, 3f, p, size)) return false;
        return true;
    }

    public static bool IsFree(StructureKind kind, Vector3 p) => IsFree(Size(kind), p);

    // Si el sitio pedido está ocupado, busca otro según el estilo del reino.
    public static Vector3 Resolve(Society society, float size, Vector3 desired) =>
        society == null || IsFree(size, desired) ? desired : TryFind(society, size, out Vector3 spot) ? spot : desired;

    public static bool TryFindSpot(Society society, StructureKind kind, out Vector3 spot) => TryFind(society, Size(kind), out spot);

    static bool TryFind(Society society, float size, out Vector3 spot)
    {
        if (!towns.TryGetValue(society, out Town town))
        {
            towns[society] = town = new Town { layout = (Layout)Random.Range(0, 3) };
            town.districts.Add(society.center);
            PlayerTools.Log(society.name + " construye en estilo " + town.layout);
        }
        float reach = society.radius * 1.3f;

        if (town.layout == Layout.Cuadricula)
        {
            float step = WorldManager.Balance.gridSpacing;
            for (int ring = 0; ring * step <= reach; ring++)
                for (int x = -ring; x <= ring; x++)
                    for (int z = -ring; z <= ring; z++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                        spot = society.center + new Vector3(x * step, 0f, z * step);
                        if (IsFree(size, spot)) return true;
                    }
        }
        else if (town.layout == Layout.Barrios)
        {
            // Un barrio nuevo solo aparece cuando los anteriores ya tienen 5 construcciones.
            bool allFull = town.districts.TrueForAll(d => CountAround(d) >= 5);
            if (allFull && Random.value < .25f) NewDistrict(society, town);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                for (int i = town.districts.Count - 1; i >= 0; i--)
                    for (int t = 0; t < 40; t++)
                    {
                        Vector2 o = Random.insideUnitCircle * 20f;
                        spot = town.districts[i] + new Vector3(o.x, 0f, o.y);
                        if (IsFree(size, spot)) return true;
                    }
                NewDistrict(society, town);
            }
        }

        for (int i = 0; i < 120; i++)
        {
            Vector2 o = Random.insideUnitCircle * reach;
            spot = society.RandomSettlementCenter() + new Vector3(o.x, 0f, o.y);
            if (IsFree(size, spot)) return true;
        }
        spot = Vector3.zero;
        return false;
    }

    static int CountAround(Vector3 p)
    {
        int count = 0;
        foreach (var s in ProductionStructure.All)
            if (s != null && Vector3.Distance(s.transform.position, p) < 22f) count++;
        return count;
    }

    static void NewDistrict(Society society, Town town)
    {
        for (int i = 0; i < 60; i++)
        {
            Vector2 o = Random.insideUnitCircle.normalized * Random.Range(45f, Mathf.Max(55f, society.radius * 1.3f));
            Vector3 p = society.center + new Vector3(o.x, 0f, o.y);
            if (Water.Contains(p, 15f) || town.districts.Exists(d => Vector3.Distance(d, p) < 45f)) continue;
            town.districts.Add(p);
            return;
        }
    }
}
