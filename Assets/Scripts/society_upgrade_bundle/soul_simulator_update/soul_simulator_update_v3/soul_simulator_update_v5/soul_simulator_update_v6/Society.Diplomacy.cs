using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum DiplomaticGiftKind { Comida, Piedra, Hierro, Diamante, Oro }

public partial class Society
{
    readonly Dictionary<Society, float> diplomaticRelations = new Dictionary<Society, float>();
    readonly Dictionary<Society, float> nextDiplomaticTradeAt = new Dictionary<Society, float>();
    bool diplomacyInitialized;

    public bool IsClosedKingdom { get; private set; }
    public bool IsTerritorial { get; private set; }
    public bool AcceptsTrade { get; private set; }
    public bool AllowsForeignMiners { get; private set; }

    public float RelationshipWith(Society other)
    {
        if (other == null || other == this) return 100f;
        return diplomaticRelations.TryGetValue(other, out float value) ? value : 0f;
    }

    public string RelationshipLabel(Society other)
    {
        float value = RelationshipWith(other);
        if (value > 50f) return "Amistad";
        if (value <= -60f) return "Enemistad";
        if (value < -20f) return "Tensión";
        return "Neutral";
    }

    public void SetRelationship(Society other, float value)
    {
        if (other == null || other == this) return;
        value = Mathf.Clamp(value, -100f, 100f);
        diplomaticRelations[other] = value;
        other.diplomaticRelations[this] = value;
    }

    public void AdjustRelationship(Society other, float delta)
    {
        if (other == null || other == this || Mathf.Abs(delta) < .00001f) return;
        SetRelationship(other, RelationshipWith(other) + delta);
    }

    public void EnsureDiplomacyInitialized()
    {
        if (diplomacyInitialized) return;
        DiplomacySystem settings = DiplomacySystem.Instance;
        float closedChance = settings != null ? settings.closedKingdomChance : .18f;
        float territorialChance = settings != null ? settings.territorialKingdomChance : .35f;
        float tradeChance = settings != null ? settings.tradeWillingnessChance : .7f;
        float minerChance = settings != null ? settings.foreignMinerPermissionChance : .35f;

        IsClosedKingdom = Random.value < closedChance;
        IsTerritorial = IsClosedKingdom || Random.value < territorialChance;
        AcceptsTrade = !IsClosedKingdom && Random.value < tradeChance;
        AllowsForeignMiners = Random.value < minerChance;
        diplomacyInitialized = true;

        foreach (Society other in WorldManager.Societies)
        {
            if (other == null || other == this) continue;
            if (!diplomaticRelations.ContainsKey(other)) SetRelationship(other, 0f);
        }
    }

    public void SetClosedKingdom(bool closed)
    {
        EnsureDiplomacyInitialized();
        IsClosedKingdom = closed;
        AcceptsTrade = !closed;
        if (closed) IsTerritorial = true;
        PlayerTools.Log(name + (closed ? " cerró sus fronteras comerciales" : " abrió sus fronteras comerciales"));
    }

    public void SetTerritorial(bool territorial)
    {
        EnsureDiplomacyInitialized();
        IsTerritorial = territorial || IsClosedKingdom;
    }

    public void SetForeignMinerAccess(bool allowed)
    {
        EnsureDiplomacyInitialized();
        AllowsForeignMiners = allowed;
    }

    public bool CanTradeWith(Society other)
    {
        EnsureDiplomacyInitialized();
        if (other == null || other == this || enemies.ContainsKey(other) || other.enemies.ContainsKey(this)) return false;
        other.EnsureDiplomacyInitialized();
        return !IsClosedKingdom && !other.IsClosedKingdom && AcceptsTrade && other.AcceptsTrade;
    }

    public float DiplomaticStrengthScore()
    {
        return Warriors * 3f + members.Count + farm * 20f + level * 15f + treasuryGold * .02f + totalKills * .1f;
    }

    public bool GiveGift(Society recipient, DiplomaticGiftKind kind)
    {
        if (recipient == null || recipient == this) return false;
        float fraction = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.giftStockFraction : .1f;
        int amount;
        float goldAmount;

        switch (kind)
        {
            case DiplomaticGiftKind.Comida:
                if (food < 1f) return false;
                amount = Mathf.Max(1, Mathf.FloorToInt(food * fraction));
                amount = Mathf.Min(amount, Mathf.FloorToInt(food));
                food -= amount;
                recipient.food += amount;
                break;
            case DiplomaticGiftKind.Piedra:
                amount = GiftMineral(ref stone, recipient, DiplomaticGiftKind.Piedra, fraction);
                if (amount <= 0) return false;
                break;
            case DiplomaticGiftKind.Hierro:
                amount = GiftMineral(ref iron, recipient, DiplomaticGiftKind.Hierro, fraction);
                if (amount <= 0) return false;
                break;
            case DiplomaticGiftKind.Diamante:
                amount = GiftMineral(ref diamond, recipient, DiplomaticGiftKind.Diamante, fraction);
                if (amount <= 0) return false;
                break;
            default:
                if (treasuryGold < 1f) return false;
                goldAmount = Mathf.Max(1f, treasuryGold * fraction);
                goldAmount = Mathf.Min(goldAmount, treasuryGold);
                treasuryGold -= goldAmount;
                recipient.treasuryGold += goldAmount;
                amount = Mathf.RoundToInt(goldAmount);
                break;
        }

        float bonus = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.giftRelationBonus : 30f;
        AdjustRelationship(recipient, bonus);
        PlayerTools.Log(name + " regaló " + amount + " de " + kind + " a " + recipient.name + " (+" + bonus + " relación)");
        return true;
    }

    int GiftMineral(ref int stock, Society recipient, DiplomaticGiftKind kind, float fraction)
    {
        if (stock <= 0) return 0;
        int amount = Mathf.Clamp(Mathf.Max(1, Mathf.FloorToInt(stock * fraction)), 1, stock);
        stock -= amount;
        switch (kind)
        {
            case DiplomaticGiftKind.Piedra: recipient.stone += amount; break;
            case DiplomaticGiftKind.Hierro: recipient.iron += amount; break;
            case DiplomaticGiftKind.Diamante: recipient.diamond += amount; break;
        }
        return amount;
    }

    public bool TryTradeDiamondForIron(Society partner) => TryExchange(this, partner, Mineral.Diamond, Mineral.Iron, 20);
    public bool TryTradeDiamondForStone(Society partner) => TryExchange(this, partner, Mineral.Diamond, Mineral.Stone, 100);
    public bool TryTradeIronForStone(Society partner) => TryExchange(this, partner, Mineral.Iron, Mineral.Stone, 5);

    enum Mineral { Stone, Iron, Diamond }

    static bool TryExchange(Society seller, Society buyer, Mineral sold, Mineral payment, int ratio)
    {
        if (seller == null || buyer == null || !seller.CanTradeWith(buyer)) return false;
        int sellerStock = seller.GetMineral(sold);
        int buyerStock = buyer.GetMineral(payment);

        // El vendedor nunca ofrece más del 50% de su inventario.
        // El comprador limita la cantidad según el recurso que realmente tiene.
        int maxBySeller = Mathf.FloorToInt(sellerStock * .5f);
        int maxByBuyer = buyerStock / Mathf.Max(1, ratio);
        int maxQuantity = Mathf.Min(maxBySeller, maxByBuyer);
        if (maxQuantity < 1) return false;

        int quantity = Random.Range(1, maxQuantity + 1);
        int paymentQuantity = quantity * ratio;
        seller.AddMineralValue(sold, -quantity);
        buyer.AddMineralValue(payment, -paymentQuantity);
        seller.AddMineralValue(payment, paymentQuantity);
        buyer.AddMineralValue(sold, quantity);

        float bonus = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.tradeRelationBonus : 10f;
        seller.AdjustRelationship(buyer, bonus);
        PlayerTools.Log("Comercio: " + seller.name + " entregó " + quantity + " " + sold + " a " + buyer.name
            + " por " + paymentQuantity + " " + payment + " (+" + bonus + " relación)");
        return true;
    }

    int GetMineral(Mineral mineral)
    {
        return mineral == Mineral.Stone ? stone : mineral == Mineral.Iron ? iron : diamond;
    }

    void AddMineralValue(Mineral mineral, int amount)
    {
        if (mineral == Mineral.Stone) stone += amount;
        else if (mineral == Mineral.Iron) iron += amount;
        else diamond += amount;
    }

    internal void TryAutomaticTradeWith(Society other)
    {
        if (other == null || other == this) return;
        if (nextDiplomaticTradeAt.TryGetValue(other, out float next) && Time.time < next) return;
        float interval = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.automaticTradeIntervalSeconds : 75f;
        float chance = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.automaticTradeAttemptChance : .3f;
        nextDiplomaticTradeAt[other] = Time.time + Mathf.Max(1f, interval);

        if (!CanTradeWith(other) || Random.value > chance) return;
        int option = Random.Range(0, 6);
        bool success = false;
        switch (option)
        {
            case 0: success = TryTradeDiamondForIron(other); break;
            case 1: success = other.TryTradeDiamondForIron(this); break;
            case 2: success = TryTradeDiamondForStone(other); break;
            case 3: success = other.TryTradeDiamondForStone(this); break;
            case 4: success = TryTradeIronForStone(other); break;
            case 5: success = other.TryTradeIronForStone(this); break;
        }
        // Si el trato sorteado no es viable, se intenta otra combinación disponible.
        if (success) return;
        if (!TryTradeDiamondForIron(other) && !other.TryTradeDiamondForIron(this)
            && !TryTradeDiamondForStone(other) && !other.TryTradeDiamondForStone(this)
            && !TryTradeIronForStone(other))
            other.TryTradeIronForStone(this);
    }

    internal void ApplyTerritorialDiplomacyPenalty(float deltaTime)
    {
        EnsureDiplomacyInitialized();
        if (!IsTerritorial || deltaTime <= 0f) return;
        float rate = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.territorialLossPerUnitPerSecond : .1f;
        foreach (Society intruder in WorldManager.Societies)
        {
            if (intruder == null || intruder == this || RelationshipWith(intruder) > 50f) continue;
            int unauthorized = intruder.members.Count(unit => unit != null
                && ContainsPosition(unit.transform.position)
                && !unit.IsDiplomaticallyAuthorizedIn(this));
            if (unauthorized > 0) AdjustRelationship(intruder, -rate * unauthorized * deltaTime);
        }
    }

    internal bool IsDiplomaticWarTarget(Society other, out bool betrayal)
    {
        betrayal = false;
        if (other == null || other == this) return false;
        float relation = RelationshipWith(other);
        float hostile = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.hostilityWarThreshold : -60f;
        if (relation <= hostile) return true;

        float allyThreshold = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.allyMiningThreshold : 50f;
        float betrayalChance = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.betrayalChancePercent : 2f;
        if (relation > allyThreshold && Random.value < Mathf.Clamp01(betrayalChance / 100f))
        {
            betrayal = true;
            return true;
        }
        return false;
    }

    internal void ApplyInvasionRelationship(Society other)
    {
        float value = DiplomacySystem.Instance != null ? DiplomacySystem.Instance.invasionRelationValue : -50f;
        SetRelationship(other, value);
    }
}
