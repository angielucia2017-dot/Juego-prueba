using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum HospitalSize { Pequeno, Grande }

public class Hospital : MonoBehaviour
{
    public static readonly List<Hospital> All = new List<Hospital>();
    
    public Society owner;
    public HospitalSize size;
    public int maxPatients;
    public int maxDoctors;
    public readonly List<Unit> patients = new List<Unit>();
    public readonly List<Unit> doctors = new List<Unit>();
    
    float nextHealTick;
    Transform visuals;
    
    public static Hospital Create(Society society, HospitalSize hospitalSize, Vector3 position)
    {
        GameObject root = new GameObject(hospitalSize == HospitalSize.Pequeno ? "Hospital Pequeño" : "Hospital Grande");
        root.transform.position = Placement.Resolve(society, hospitalSize == HospitalSize.Grande ? 6f : 3.5f, position);
        Hospital hospital = root.AddComponent<Hospital>();
        hospital.Initialize(society, hospitalSize);
        return hospital;
    }
    
    void Initialize(Society society, HospitalSize hospitalSize)
    {
        owner = society;
        size = hospitalSize;
        maxDoctors = hospitalSize == HospitalSize.Pequeno ? 1 : 5;
        maxPatients = maxDoctors * 5;
        
        visuals = new GameObject("Visuales").transform;
        visuals.SetParent(transform, false);
        BuildVisuals();
        
        StructureHealth health = gameObject.AddComponent<StructureHealth>();
        health.Initialize(owner, size == HospitalSize.Pequeno ? 800f : 2000f);
        
        All.Add(this);
        if (owner != null) owner.RegisterStructure(gameObject, false);
    }
    
    void BuildVisuals()
    {
        Color wall = size == HospitalSize.Pequeno ? new Color(.9f, .9f, .9f) : new Color(.85f, .85f, .9f);
        Color roof = owner != null ? owner.color : Color.gray;
        float scale = size == HospitalSize.Pequeno ? 1f : 1.8f;
        
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 1.5f * scale, 0f),
            new Vector3(6f * scale, 3f * scale, 5f * scale), wall);
        GameObject roofObj = WorldManager.Part(visuals, PrimitiveType.Cube, 
            new Vector3(0f, 3.2f * scale, 0f), new Vector3(6.6f * scale, .5f * scale, 5.6f * scale), roof);
        roofObj.name = "Techo";
        roofObj.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        
        // Cruz roja
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 2.2f * scale, 2.51f * scale),
            new Vector3(1.2f * scale, .3f * scale, .1f * scale), Color.red);
        WorldManager.Part(visuals, PrimitiveType.Cube, new Vector3(0f, 2.2f * scale, 2.51f * scale),
            new Vector3(.3f * scale, 1.2f * scale, .1f * scale), Color.red);
    }
    
    public bool HasSpace() => patients.Count < maxPatients;
    public bool NeedsDoctors() => doctors.Count < maxDoctors;
    
    public void AddPatient(Unit unit)
    {
        if (!patients.Contains(unit) && patients.Count < maxPatients)
            patients.Add(unit);
    }
    
    public void RemovePatient(Unit unit) => patients.Remove(unit);
    
    public void AddDoctor(Unit unit)
    {
        if (!doctors.Contains(unit) && doctors.Count < maxDoctors)
            doctors.Add(unit);
    }
    
    public void RemoveDoctor(Unit unit) => doctors.Remove(unit);


    void Update()
    {
        if (owner == null || doctors.Count == 0 || patients.Count == 0) return;
        if (Time.time < nextHealTick) return;
        nextHealTick = Time.time + WorldManager.Balance.woundHalveInterval;

        int totalCapacity = doctors.Count * WorldManager.Balance.patientsPerDoctor;
        int treated = 0;

        foreach (Unit patient in patients.ToList())
        {
            // Limpieza: paciente nulo, muerto, o que ya no pertenece al reino
            if (patient == null || !patient.gameObject || patient.society != owner)
            {
                RemovePatient(patient);
                continue;
            }
            if (patient.hp >= patient.MaxHp)
            {
                RemovePatient(patient);
                continue;
            }
            if (treated >= totalCapacity) break;
            treated++;

            if (!patient.HasActiveWounds())
            {
                float healRate = patient.HasTrait(Trait.ManosVeloces)
                    ? WorldManager.Balance.fastHandsHealRate
                    : WorldManager.Balance.medicHealRate;
                patient.SetEditableCurrentHp(Mathf.Min(patient.MaxHp, patient.Hp + healRate));
            }
            patient.HalveWoundDurations();
        }
    }

    public void TransferOwner(Society newOwner)
    {
        if (newOwner == null || newOwner == owner) return;
        if (owner != null) owner.UnregisterStructure(gameObject, false);
        owner = newOwner;
        owner.RegisterStructure(gameObject, false);
    }
    
    void OnDestroy()
    {
        All.Remove(this);
        if (owner != null) owner.UnregisterStructure(gameObject, false);
    }
}