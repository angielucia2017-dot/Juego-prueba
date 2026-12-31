using UnityEngine;

public enum MinerAccessPolicy
{
    OwnAndNeutral,       // 1: solo el propio reino y tierras neutrales.
    AlliesAndPermitted,  // 2: aliados (>50) gratis; otros reinos pueden cobrar peaje.
    RaidAnyKingdom       // 3: entra en cualquier reino y saquea (-5 relación por incursión).
}

public partial class Unit
{
    public MinerAccessPolicy minerAccessPolicy = MinerAccessPolicy.OwnAndNeutral;
    Society diplomaticMiningHost;
    Society lastRaidedMiningHost;
    bool miningUsesForeignPermit;

    public string MiningPolicyLabel
    {
        get
        {
            switch (minerAccessPolicy)
            {
                case MinerAccessPolicy.AlliesAndPermitted: return "Aliados o permiso";
                case MinerAccessPolicy.RaidAnyKingdom: return "Saqueo de minerales";
                default: return "Reino propio / neutral";
            }
        }
    }

    public void CycleMiningPolicy()
    {
        minerAccessPolicy = (MinerAccessPolicy)(((int)minerAccessPolicy + 1) % 3);
        node = null;
        miningNodeSelectedAt = 0f;
        miningUsesForeignPermit = false;
        diplomaticMiningHost = null;
        lastRaidedMiningHost = null;
        work = 0f;
        PlayerTools.Log(unitName + " cambió su política minera: " + MiningPolicyLabel);
    }

    bool CanAccessDiplomaticMiningNode(ResourceNode resource)
    {
        if (resource == null || society == null) return false;
        society.EnsureDiplomacyInitialized();
        Society host = DiplomacySystem.FindOwner(resource.transform.position);
        if (host == null || host == society) return true;
        host.EnsureDiplomacyInitialized();

        if (minerAccessPolicy == MinerAccessPolicy.RaidAnyKingdom) return true;
        if (minerAccessPolicy == MinerAccessPolicy.OwnAndNeutral) return false;

        float allyThreshold = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.allyMiningThreshold : 50f;
        if (society.RelationshipWith(host) > allyThreshold) return true;
        return host.AllowsForeignMiners;
    }

    void RegisterDiplomaticMiningDestination(ResourceNode resource)
    {
        diplomaticMiningHost = resource != null ? DiplomacySystem.FindOwner(resource.transform.position) : null;
        miningUsesForeignPermit = false;
        if (society != null) society.EnsureDiplomacyInitialized();
        if (diplomaticMiningHost != null) diplomaticMiningHost.EnsureDiplomacyInitialized();

        if (diplomaticMiningHost == null || diplomaticMiningHost == society)
        {
            lastRaidedMiningHost = null;
            return;
        }

        if (minerAccessPolicy == MinerAccessPolicy.RaidAnyKingdom)
        {
            if (lastRaidedMiningHost != diplomaticMiningHost)
            {
                float penalty = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.raidRelationPenalty : 5f;
                society.AdjustRelationship(diplomaticMiningHost, -penalty);
                PlayerTools.Log(unitName + " saquea minerales en " + diplomaticMiningHost.name + " (-" + penalty + " relación)");
                lastRaidedMiningHost = diplomaticMiningHost;
            }
            return;
        }

        float threshold = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.allyMiningThreshold : 50f;
        bool ally = society.RelationshipWith(diplomaticMiningHost) > threshold;
        miningUsesForeignPermit = !ally && minerAccessPolicy == MinerAccessPolicy.AlliesAndPermitted
            && diplomaticMiningHost.AllowsForeignMiners;
    }

    void ChargeDiplomaticMiningPermit(int mineralUnits)
    {
        if (!miningUsesForeignPermit || diplomaticMiningHost == null || mineralUnits <= 0) return;
        if (family == null) Family.CreateSingle(society, this);
        if (family == null) return;

        float taxRate = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.foreignMinerTaxPerMineral : .05f;
        float totalPaid = 0f;
        // El peaje es un 5% (configurable) del oro familiar por cada unidad mineral.
        for (int i = 0; i < mineralUnits; i++)
        {
            float fee = Mathf.Min(family.gold, family.gold * Mathf.Clamp01(taxRate));
            if (fee <= .001f) break;
            family.gold -= fee;
            diplomaticMiningHost.treasuryGold += fee;
            totalPaid += fee;
        }
        if (totalPaid > .001f)
            PlayerTools.Log(unitName + " pagó " + totalPaid.ToString("0.0") + " de oro familiar a " + diplomaticMiningHost.name + " por acceso minero");
    }

    public bool IsDiplomaticallyAuthorizedIn(Society host)
    {
        if (host == null || host == society) return true;
        if (society == null) return false;
        float allyThreshold = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.allyMiningThreshold : 50f;
        if (society.RelationshipWith(host) > allyThreshold) return true;
        return role == Role.Minero && diplomaticMiningHost == host && miningUsesForeignPermit;
    }
}