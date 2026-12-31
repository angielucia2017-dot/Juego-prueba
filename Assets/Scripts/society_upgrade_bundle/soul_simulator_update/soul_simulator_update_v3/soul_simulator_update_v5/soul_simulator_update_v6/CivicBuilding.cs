using System.Collections.Generic;
using UnityEngine;

public enum CivicBuildingKind { Comedor, Teatro, EscenarioMusical }

// Edificios públicos cúbicos: comedor compartido, teatro y escenario con partículas musicales.
public class CivicBuilding : MonoBehaviour
{
    public static readonly List<CivicBuilding> All = new List<CivicBuilding>();
    public Society owner;
    public CivicBuildingKind kind;

    float nextMusicParticle;
    Transform visuals;

    public Vector3 Entrance => transform.position + Vector3.forward * -2.2f;

    public static CivicBuilding Create(Society society, CivicBuildingKind buildingKind, Vector3 position)
    {
        GameObject root = new GameObject(buildingKind.ToString());
        root.transform.position = Placement.Resolve(society, 4.5f, position);
        CivicBuilding building = root.AddComponent<CivicBuilding>();
        building.Initialize(society, buildingKind);
        return building;
    }

    void Initialize(Society society, CivicBuildingKind buildingKind)
    {
        owner = society;
        kind = buildingKind;
        visuals = new GameObject("Visuales").transform;
        visuals.SetParent(transform, false);
        All.Add(this);
        if (owner != null) owner.RegisterStructure(gameObject, false);
        BuildVisuals();
        StructureHealth health = gameObject.AddComponent<StructureHealth>();
        health.Initialize(owner, kind == CivicBuildingKind.Comedor ? 500f : 350f);
    }

    void BuildVisuals()
    {
        if (kind == CivicBuildingKind.Comedor)
        {
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 1.3f, 0f),
                new Vector3(6f, 2.6f, 5f), new Color(.72f, .58f, .38f));
            GameObject roof = WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 2.9f, 0f),
                new Vector3(6.6f, .55f, 5.6f), owner != null ? owner.color : Color.gray);
            roof.name = "Techo";
            roof.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .9f, -2.55f),
                new Vector3(1.4f, 1.8f, .15f), new Color(.3f, .18f, .1f));
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .45f, 0f),
                new Vector3(4.3f, .35f, 3.4f), new Color(.45f, .3f, .18f));
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(-1.2f, .9f, .3f),
                new Vector3(1.1f, .2f, 1.7f), new Color(.55f, .33f, .16f));
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(1.2f, .9f, .3f),
                new Vector3(1.1f, .2f, 1.7f), new Color(.55f, .33f, .16f));
        }
        else if (kind == CivicBuildingKind.Teatro)
        {
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 1.5f, 0f),
                new Vector3(8f, 3f, 7f), new Color(.48f, .25f, .2f));
            GameObject roof = WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 3.15f, 0f),
                new Vector3(8.6f, .45f, 7.6f), owner != null ? owner.color : Color.gray);
            roof.name = "Techo";
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .55f, 3.15f),
                new Vector3(4.8f, 1.1f, .35f), new Color(.24f, .12f, .1f));
            for (int i = -1; i <= 1; i++)
                WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(i * 2f, .65f, -1.5f),
                    new Vector3(1.25f, .4f, 1f), new Color(.75f, .56f, .28f));
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 1f, -2.55f),
                new Vector3(5f, .25f, .7f), new Color(.7f, .12f, .18f));
        }
        else
        {
            // Escenario abierto para practicar música en grupo.
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, .18f, 0f),
                new Vector3(9f, .35f, 7f), new Color(.48f, .34f, .2f));
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 1.1f, 2.6f),
                new Vector3(6f, 1.8f, .25f), new Color(.35f, .2f, .12f));
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(-3.2f, .9f, 2.6f),
                new Vector3(.25f, 1.8f, 5.4f), new Color(.35f, .2f, .12f));
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(3.2f, .9f, 2.6f),
                new Vector3(.25f, 1.8f, 5.4f), new Color(.35f, .2f, .12f));
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(-1.5f, .8f, -.7f),
                new Vector3(.5f, 1.3f, .5f), new Color(.72f, .38f, .12f));
            WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(1.5f, .8f, -.7f),
                new Vector3(.5f, 1.3f, .5f), new Color(.15f, .48f, .72f));
        }
    }

    void Update()
    {
        if (kind != CivicBuildingKind.EscenarioMusical || Time.time < nextMusicParticle) return;
        nextMusicParticle = Time.time + Random.Range(.25f, .55f);
        Vector3 local = new Vector3(Random.Range(-2.6f, 2.6f), Random.Range(1.4f, 2.6f), Random.Range(-1.5f, 1.8f));
        Color[] colors = { new Color(1f, .8f, .18f), new Color(.25f, .8f, 1f), new Color(.9f, .3f, .8f), Color.white };
        GameObject note = WorldManager.Part(visuals, PrimitiveType.Cube, local, Vector3.one * Random.Range(.12f, .22f),
            colors[Random.Range(0, colors.Length)]);
        note.name = "Partícula musical";
        Destroy(note, 1.1f);
        StartCoroutine(FloatNote(note.transform));
    }

    System.Collections.IEnumerator FloatNote(Transform note)
    {
        float elapsed = 0f;
        Vector3 start = note.localPosition;
        while (elapsed < 1f && note != null)
        {
            elapsed += Time.deltaTime;
            note.localPosition = start + Vector3.up * elapsed * 1.1f;
            note.localScale = Vector3.one * Mathf.Lerp(.18f, .05f, elapsed);
            yield return null;
        }
    }

    public void TransferOwner(Society newOwner)
    {
        if (newOwner == null || newOwner == owner) return;
        if (owner != null) owner.UnregisterStructure(gameObject, false);
        owner = newOwner;
        owner.RegisterStructure(gameObject, false);
        Transform roof = visuals != null ? visuals.Find("Techo") : null;
        if (roof != null)
        {
            Renderer renderer = roof.GetComponent<Renderer>();
            if (renderer != null) renderer.material.color = owner.color;
        }
        StructureHealth health = GetComponent<StructureHealth>();
        if (health != null) health.TransferOwner(owner);
    }

    void OnDestroy()
    {
        All.Remove(this);
        if (owner != null) owner.UnregisterStructure(gameObject, false);
    }
}
