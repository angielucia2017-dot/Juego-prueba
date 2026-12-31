using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum Role { Ninguno, Granjero, Guerrero, Gobierno, Minero, Medico }

public partial class Unit : MonoBehaviour
{
    public static readonly List<Unit> All = new List<Unit>();


    // Cicatrices y moretones por parte del cuerpo (0-5)
    public readonly int[] scars = new int[6];
    public readonly int[] bruises = new int[6];
    float stareUntil = 0f;
    float attackAnimTimer = 0f;
    public Society society;
    public Role role;

    float work, cooldown, nextWander;
    bool permanentMiner;

    // Overrides editables desde el panel de personaje. -1 significa "usar balance normal".
    float customMaxHp = -1f;
    float customFoodNeed = -1f;
    float customSpeedBonus = -999f;
    float customSwordDamage = -1f;
    float customBowDamage = -1f;
    float customMeleeAttackIntervalMultiplier = -1f;
    float customBowAttackIntervalMultiplier = -1f;

    public bool IsPermanentMiner => permanentMiner;
    public bool sword, shield, bow, armed, mounted, armored;
    public int weaponTier { get; private set; }
    Vector3 wander;
    ResourceNode node;
    ProductionStructure productionSite;
    Renderer body, head;
    Renderer[] outfitParts;
    GameObject weapons, crown;

    // Maestría independiente por arma.
    float swordTrainingSeconds, bowTrainingSeconds;
    float nextTrainingDecision, trainingEndsAt;
    bool training, trainingBow;

    // Experiencia minera: piedra desbloquea hierro; hierro desbloquea diamante.
    float stoneMined, ironMined, diamondMined; // Nuevo: diamantes
    public float DiamondMined => diamondMined;
    public int MinerLevel => ironMined >= WorldManager.Balance.ironMinedForMinerLevel2 ? 2 :
        stoneMined >= WorldManager.Balance.stoneMinedForMinerLevel1 ? 1 : 0;
    public float StoneMined => stoneMined;
    public float IronMined => ironMined;

    // Mejora individual del arma: el soldado visita al minero y espera el trabajo.
    Unit upgradeMiner;
    int upgradeTargetTier;
    float upgradeWork;
    float nextWeaponAttempt;
    bool fleeingHome;
    bool fleeingToHome;
    public float timeHidingInHouse; // Tiempo que lleva escondido en esta guerra
    bool usedHospitalThisWar;
    bool isSheltered;
    float shelterHealRate = 5f; // Vida que recupera por segundo en casa
    float wakeAt;
    float miningNodeSelectedAt;
    ResourceNode previousMiningNode;
    bool movingHome;
    Vector3 sleepHome;
    // Getters de lectura para el panel de personaje (PlayerTools).
    public bool HasSword => sword;
    public bool HasShield => shield;
    public bool HasBow => bow;
    public bool HasArmor => armored;
    public bool IsArmed => armed;
    // true = el jugador editó el equipo a mano y el reino no debe pisarlo.
    public bool manualLoadout { get; private set; }
    public static Unit Create(Vector3 position)
    {
        GameObject root = new GameObject("Persona");
        root.transform.position = position;
        Unit unit = root.AddComponent<Unit>();
        // Silueta cúbica low-poly: torso y cabeza construidos con bloques.
        unit.body = WorldManager.Part(root.transform, PrimitiveType.Cube,
            new Vector3(0f, .98f, 0f), new Vector3(.78f, 1.12f, .58f), Color.white).GetComponent<Renderer>();
        unit.head = WorldManager.Part(root.transform, PrimitiveType.Cube,
            new Vector3(0f, 1.82f, 0f), new Vector3(.62f, .62f, .62f), new Color(.9f, .76f, .61f)).GetComponent<Renderer>();
        Renderer armLeft = WorldManager.Part(root.transform, PrimitiveType.Cube,
            new Vector3(-.52f, 1.02f, 0f), new Vector3(.22f, .88f, .28f), Color.white).GetComponent<Renderer>();
        Renderer armRight = WorldManager.Part(root.transform, PrimitiveType.Cube,
            new Vector3(.52f, 1.02f, 0f), new Vector3(.22f, .88f, .28f), Color.white).GetComponent<Renderer>();
        Renderer legLeft = WorldManager.Part(root.transform, PrimitiveType.Cube,
            new Vector3(-.22f, .28f, 0f), new Vector3(.25f, .56f, .3f), new Color(.22f, .2f, .18f)).GetComponent<Renderer>();
        Renderer legRight = WorldManager.Part(root.transform, PrimitiveType.Cube,
            new Vector3(.22f, .28f, 0f), new Vector3(.25f, .56f, .3f), new Color(.22f, .2f, .18f)).GetComponent<Renderer>();
        unit.outfitParts = new[] { unit.body, armLeft, armRight, legLeft, legRight };
        unit.crown = WorldManager.Part(root.transform, PrimitiveType.Cube,
            new Vector3(0f, 2.25f, 0f), new Vector3(.6f, .2f, .6f), Color.yellow);
        unit.crown.SetActive(false);
        unit.wander = position;
        unit.nextWeaponAttempt = Time.time + 180f;
        unit.Init();
        All.Add(unit);
        return unit;
    }
    public void HalveWoundDurations()
    {
        // Reduce la duración restante de todas las heridas a la mitad
        foreach (var w in wounds)
        {
            float remaining = w.until - Time.time;
            if (remaining > 0f) w.until = Time.time + remaining * 0.5f;
        }
    }

    public bool IsWounded => wounds.Count > 0 || hp < MaxHp * 0.8f;
    public void SetColor(Color color)
    {
        if (outfitParts == null) return;
        foreach (Renderer part in outfitParts)
            if (part) part.material.color = color;
    }

    public void SetPermanentMiner(bool value)
    {
        permanentMiner = value;
        if (value) SetRole(Role.Minero);
    }

    public void SetEditableMaxHp(float value)
    {
        customMaxHp = Mathf.Max(10f, value);
        hp = Mathf.Clamp(hp, 1f, MaxHp);
    }
    public void SetMilitaryProfile(bool archer, bool cavalry, bool armor)
    {
        if (role != Role.Guerrero) return;
        // Manco no puede usar escudo ni montar bien
        if (Has(Trait.Manco))
        {
            cavalry = false;
        }
        bool changed = bow != archer || mounted != cavalry || armored != armor
            || sword != !archer || shield != !archer;
        if (!changed) return;

        bow = archer;
        sword = !archer;
        shield = !archer && !Has(Trait.Manco); // Manco nunca lleva escudo
        mounted = cavalry;
        armored = armor;
        // la vida por partes ya se ajusta en proporción
        if (armed) BuildEquipment();
    }

    public void SetEditableCurrentHp(float value) => hp = Mathf.Clamp(value, 1f, MaxHp);
    public void SetEditableFoodNeed(float value) => customFoodNeed = Mathf.Max(.1f, value);
    public void SetEditableSpeedBonus(float value) => customSpeedBonus = value;
    public void SetEditableSwordDamage(float value) => customSwordDamage = Mathf.Max(1f, value);
    public void SetEditableBowDamage(float value) => customBowDamage = Mathf.Max(1f, value);
    public void SetEditableAttackIntervalMultiplier(bool shoot, float value)
    {
        float clamped = Mathf.Clamp(value, .1f, 3f);
        if (shoot) customBowAttackIntervalMultiplier = clamped;
        else customMeleeAttackIntervalMultiplier = clamped;
    }

    public void ResetEditableStats()
    {
        customMaxHp = -1f;
        customFoodNeed = -1f;
        customSpeedBonus = -999f;
        customSwordDamage = -1f;
        customBowDamage = -1f;
        customMeleeAttackIntervalMultiplier = -1f;
        customBowAttackIntervalMultiplier = -1f;
        hp = Mathf.Clamp(hp, 1f, MaxHp);
    }

    public void SetRole(Role newRole)
    {
        // Los mineros asignados como especialistas conservan su puesto incluso
        // cuando la sociedad recalcula sus proporciones de trabajo.
        if (permanentMiner && newRole != Role.Minero) newRole = Role.Minero;
        if (newRole == Role.Minero) permanentMiner = true;

        if (role != newRole)
        {
            work = 0f;
            node = null;
            productionSite = null;
        }
        role = newRole;
        if (head)
        {
            head.material.color = newRole == Role.Granjero ? new Color(.9f, .8f, .3f) :
                newRole == Role.Medico ? new Color(.2f, .8f, .5f) :
                newRole == Role.Guerrero ? new Color(.7f, .1f, .1f) :
                newRole == Role.Minero ? new Color(.35f, .35f, .4f) :
                newRole == Role.Gobierno ? new Color(.5f, .2f, .7f) : Color.white;
        }
        if (crown) crown.SetActive(newRole == Role.Gobierno);
        if (weapons) weapons.SetActive(newRole == Role.Guerrero);
        if (newRole == Role.Guerrero && society != null)
        {
            if (!armed) Equip(); // Todo guerrero entra en servicio con equipo de madera.
            else RefreshEquipment(); // También limita el equipo de soldados absorbidos por otro reino.
        }

        if (newRole != Role.Guerrero)
        {
            training = false;
            upgradeMiner = null;
        }
        if (newRole != Role.Minero)
        {
            miningNodeSelectedAt = 0f;
            previousMiningNode = null;
        }
    }

    void Update()
    {
        ApplySeparation(); // evitar solapamiento
        if (LifeSystemsRoutine()) return;
        cooldown -= Time.deltaTime;

        // Animación de golpe (Squash & Stretch con pivote en la base)
        if (attackAnimTimer > 0f)
        {
            attackAnimTimer -= Time.deltaTime;
            float t = attackAnimTimer / 0.25f; // De 1 a 0
            float baseScale = LifeVisualScale * (Has(Trait.Titan) ? TraitSettings(Trait.Titan).scaleMultiplier :
                              Has(Trait.Grande) ? TraitSettings(Trait.Grande).scaleMultiplier : 1f);

            // CLAVE: Guardamos la rotación Y actual para no perder hacia dónde mira la unidad
            float currentYaw = transform.eulerAngles.y;

            if (t > 0.5f)
            {
                // Preparando: se echa hacia atrás (rotación en X) y se estira
                float lean = Mathf.Lerp(0f, -25f, (t - 0.5f) * 2f);
                transform.localRotation = Quaternion.Euler(lean, currentYaw, 0f);
                transform.localScale = Vector3.one * baseScale * (1f + (1f - t) * 0.15f);
            }
            else
            {
                // Golpeando: vuelve a la postura normal, pero mantiene hacia dónde mira
                transform.localRotation = Quaternion.Euler(0f, currentYaw, 0f);
                transform.localScale = Vector3.one * baseScale;
            }
        }
        else
        {
            // Si no está animando un golpe, solo aseguramos la escala base.
            // NO tocamos la rotación: dejamos que MoveTo() o el entrenamiento la controlen.
            float baseScale = LifeVisualScale * (Has(Trait.Titan) ? TraitSettings(Trait.Titan).scaleMultiplier :
                              Has(Trait.Grande) ? TraitSettings(Trait.Grande).scaleMultiplier : 1f);

            // Pequeño check para evitar asignaciones innecesarias cada frame
            if (transform.localScale.x != baseScale)
            {
                transform.localScale = Vector3.one * baseScale;
            }
        }
        if (DownedRoutine()) return;
        if (MentalRoutine()) return;
        if (HandleSleep()) return;
        if (HumanityRoutine()) return;
        if (SocialActivityRoutine()) return;

        if (society == null) { Seek(); return; }

        if (role == Role.Granjero) Farm();
        else if (role == Role.Minero) Mine();
        else if (role == Role.Guerrero)
        {
            if (UpdateWeaponUpgrade()) return;
            Fight();
        }
        else if (role == Role.Medico)
        {
            WorkAsMedic();
        }
        else Wander(society.RandomSettlementCenter(), 6f);
    }
    void WorkAsMedic()
    {
        if (society == null) return;
        if (DayNight.Night && !Has(Trait.Insomnio))
        {
            Wander(society.RandomSettlementCenter(), 12f);
            return;
        }

        // Buscar hospital del reino
        Hospital hospital = Hospital.All.FirstOrDefault(h => h.owner == society && h.NeedsDoctors());
        if (hospital != null)
        {
            if (!MoveTo(hospital.transform.position, 2f, 4.5f)) return;
            hospital.AddDoctor(this);
            return;
        }

        // Si no hay hospital o está lleno, deambular
        Wander(society.RandomSettlementCenter(), 10f);
    }
    void ApplySeparation()
    {
        Vector3 separation = Vector3.zero;
        float minDistance = 1.5f;

        foreach (Unit other in All)
        {
            if (other == null || other == this) continue;
            float distance = Vector3.Distance(transform.position, other.transform.position);
            if (distance < minDistance && distance > 0.01f)
            {
                Vector3 direction = (transform.position - other.transform.position).normalized;
                separation += direction * (minDistance - distance);
            }
        }

        if (separation.sqrMagnitude > 0.01f)
        {
            transform.position += separation * Time.deltaTime * 2f;
        }
    }
    bool HandleSleep()
    {
        if (Has(Trait.Insomnio))
        {
            IsSleeping = false;
            movingHome = false;
            return false;
        }

        bool mustStayAwake = society != null && society.ShouldStayAwake(this);
        if (IsSleeping)
        {
            if (mustStayAwake || Time.time >= wakeAt)
            {
                if (!mustStayAwake && Time.time >= wakeAt) NotifySleepFinished();
                IsSleeping = false;
                movingHome = false;
            }
            else return true;
        }

        bool needsSleep = DayNight.Night && !mustStayAwake && society != null;
        if (!needsSleep) { movingHome = false; return false; }
        if (society.houses.Count == 0) { movingHome = false; return false; }

        // Calcula un destino una sola vez para no cambiar entre dos casas al caminar.
        if (!movingHome)
        {
            sleepHome = society.GetHomePosition(this);
            movingHome = true;
        }
        if (!MoveTo(sleepHome, 1.8f, 5f)) return true;

        movingHome = false;
        IsSleeping = true;

        float sleepHours = 8f + traits.Sum(trait => WorldManager.Balance.GetTrait(trait).sleepHoursBonus);
        wakeAt = Time.time + sleepHours * DayNight.SecondsPerGameHour;
        training = false;
        return true;
    }

    bool MoveTo(Vector3 target, float stopDistance, float speed = 6f)
    {
        target.y = 0f;
        speed = Mathf.Max(1f, speed + SpeedBonus);

        // Buff de velocidad para unidades heridas
        if (hp < MaxHp * 0.5f && society != null && society.enemies.Count > 0)
        {
            speed *= (1f + WorldManager.Balance.woundedFleeSpeedBonus);
        }

        speed *= PerformanceMultiplier * ChildSpeedVariation * LegFactor;
        if (mounted && role == Role.Guerrero) speed *= 1.7f;
        if (society != null) speed *= society.SpeedFactor(role);

        if (Vector3.Distance(transform.position, target) <= stopDistance) return true;

        movedFrame = Time.frameCount;
        transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);

        Vector3 direction = target - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > .01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 8f * Time.deltaTime);

        return false;
    }
    public float GetMissChance(Unit target, bool isMelee)
    {
        SimulationBalance b = WorldManager.Balance;
        float baseMiss = isMelee ? b.baseMeleeMissChance : b.normalBowMissChance;
        float masterMiss = isMelee ? b.masteredMeleeMissChance : b.masteredBowMissChance;

        float mastery = isMelee ? SwordMastery : BowMastery;
        float masteryFactor = mastery / Mathf.Max(1f, b.masteryMaxLevel);
        float chance = Mathf.Lerp(baseMiss, masterMiss, masteryFactor);

        if (target != null)
        {
            float speedFactor = Mathf.Clamp01(target.SpeedBonus / 15f);
            chance += b.maxSpeedMissPenalty * speedFactor;

            if (target.Has(Trait.Grande)) chance += b.largeUnitMissPenalty;
            if (target.Has(Trait.Titan)) chance += b.titanMissPenalty;
        }

        return Mathf.Clamp01(chance);
    }
    void Wander(Vector3 around, float radius)
    {
        if (Time.time > nextWander)
        {
            nextWander = Time.time + Random.Range(2f, 5f);
            Vector2 randomPoint = Random.insideUnitCircle * radius;
            wander = around + new Vector3(randomPoint.x, 0f, randomPoint.y);
            wander.x = Mathf.Clamp(wander.x, -WorldManager.Half + 3f, WorldManager.Half - 3f);
            wander.z = Mathf.Clamp(wander.z, -WorldManager.Half + 3f, WorldManager.Half - 3f);
        }
        MoveTo(wander, .5f, 2.5f);
    }

    void Seek()
    {
        Unit nearest = All.Where(other => other != this && other.society == null)
            .OrderBy(other => (other.transform.position - transform.position).sqrMagnitude)
            .FirstOrDefault();
        if (nearest != null) MoveTo(nearest.transform.position, 3f, 4f);
        else Wander(transform.position, 5f);
    }

    float CollectionDuration(bool animalTask, StructureKind? siteKind = null)
    {
        float duration = WorldManager.Balance.collectionSeconds * (society.farm >= 1 ? .75f : 1f);
        if (Has(Trait.ManosVeloces)) duration *= WorldManager.Balance.GetTrait(Trait.ManosVeloces).collectionTimeMultiplier;
        if (animalTask && Has(Trait.Ganadero)) duration *= WorldManager.Balance.GetTrait(Trait.Ganadero).collectionTimeMultiplier;
        if (siteKind == StructureKind.Corral && Has(Trait.Ganadero)) duration *= WorldManager.Balance.GetTrait(Trait.Ganadero).collectionTimeMultiplier;
        if (siteKind == StructureKind.Parcela && Has(Trait.Agricultor)) duration *= WorldManager.Balance.GetTrait(Trait.Agricultor).collectionTimeMultiplier;
        if (siteKind == StructureKind.PuestoPesca && Has(Trait.Pescador)) duration *= WorldManager.Balance.GetTrait(Trait.Pescador).collectionTimeMultiplier;
        return Mathf.Max(.2f, duration);
    }

    void Farm()
    {
        if (society == null) return;
        if (DayNight.Night)
        {
            if (Has(Trait.Insomnio)) Wander(society.RandomSettlementCenter(), 12f);
            return;
        }

        EnsureProductionSites();
        if (FishAtPort()) return;

        // Prioridad 1: recoger la producción acumulada (no entra sola al almacén).
        ProductionStructure stocked = ProductionStructure.All
            .Where(site => site != null && site.owner == society && site.HasFoodToCollect)
            .OrderBy(site => (site.transform.position - transform.position).sqrMagnitude)
            .FirstOrDefault();
        if (stocked != null)
        {
            if (productionSite != stocked || node != null) work = 0f;
            productionSite = stocked;
            node = null;
            if (!MoveTo(stocked.transform.position, 2f, 4.5f)) return;
            work += Time.deltaTime * PerformanceMultiplier;
            if (work < CollectionDuration(false, stocked.kind)) return;
            work = 0f;
            float collected = stocked.CollectFood();
            if (collected > 0f)
            {
                FoodType producedType = stocked.kind == StructureKind.Corral ? FoodType.Carne
                    : stocked.kind == StructureKind.PuestoPesca ? FoodType.Pez
                    : stocked.kind == StructureKind.Parcela && society.HasMill && UnityEngine.Random.value < .5f
                        ? FoodType.Pan : FoodType.Fruta;

                float edibleAmount = society.CreditProduction(this, collected);
                if (edibleAmount > 0f) CarryFoodToComedor(producedType, edibleAmount);
                RecordHumanHarvest(collected);
            }

            return;
        }

        // Producción nivel 2: capturar animales y llevarlos a un corral.
        if (society.ProductionLevel >= 2)
        {
            ResourceNode animal = node != null && node.Available && node.IsAnimal
                ? node
                : ResourceNode.All.Where(resource => resource != null && resource.Available && resource.IsAnimal
                    && society.ContainsPosition(resource.transform.position, 45f))
                    .OrderBy(resource => (resource.transform.position - transform.position).sqrMagnitude)
                    .FirstOrDefault();
            if (animal != null)
            {
                if (node != animal || productionSite != null) work = 0f;
                node = animal;
                productionSite = null;
                if (!MoveTo(animal.transform.position, 2f, 4.5f)) return;
                work += Time.deltaTime;
                if (work < CollectionDuration(true)) return;
                work = 0f;

                ProductionStructure pen = ProductionStructure.All.Where(site => site != null
                    && site.owner == society && site.kind == StructureKind.Corral && site.animals < 8)
                    .OrderBy(site => (site.transform.position - animal.transform.position).sqrMagnitude)
                    .FirstOrDefault();
                if (pen == null)
                {
                    Vector2 offset = Random.insideUnitCircle * 8f;
                    pen = ProductionStructure.Create(society, StructureKind.Corral,
                        animal.transform.position + new Vector3(offset.x, 0f, offset.y));
                }
                pen.AddAnimal(animal.kind);
                animal.Remove();
                node = null;
                PlayerTools.Log(nameForLog() + " llevó un " + animal.kind + " al corral");
                return;
            }
        }

        // Producción nivel 3: puestos colocados en zonas de pesca.
        if (society.ProductionLevel >= 3)
        {
            ResourceNode fishingZone = ResourceNode.All.FirstOrDefault(resource => resource != null
                && resource.kind == Kind.Pez && resource.Available
                && society.ContainsPosition(resource.transform.position, 15f));
            if (fishingZone != null && fishingZone.FishingPost == null)
            {
                ProductionStructure.CreateFishingPost(society, fishingZone);
                return;
            }
        }

        // Nivel 0 no permite interactuar con animales: solo recolectar bayas silvestres.
        // Esta recolección continúa disponible en niveles superiores cuando falta trabajo.
        ResourceNode berries = node != null && node.kind == Kind.Bayas && node.Available
            ? node
            : ResourceNode.All.Where(resource => resource != null && resource.Available
                && resource.kind == Kind.Bayas
                && society.ContainsPosition(resource.transform.position, 45f))
                .OrderBy(resource => (resource.transform.position - transform.position).sqrMagnitude)
                .FirstOrDefault();
        if (berries != null)
        {
            if (node != berries || productionSite != null) work = 0f;
            node = berries;
            productionSite = null;
            if (!MoveTo(berries.transform.position, 1.8f, 4.5f)) return;
            work += Time.deltaTime;
            if (work < CollectionDuration(false)) return;
            work = 0f;
            float gathered = berries.Harvest(3f);
            if (gathered > 0f)
            {
                float edibleAmount = society.CreditProduction(this, gathered);
                if (edibleAmount > 0f) CarryFoodToComedor(FoodType.Fruta, edibleAmount);
                RecordHumanHarvest(gathered);
            }
            return;
        }

        node = null;
        productionSite = null;
        Wander(society.RandomSettlementCenter(), 15f);
    }

    string nameForLog() => unitName;
    void EnsureProductionSites()
    {
        if (society.ProductionLevel >= 1)
        {
            int targetPlots = Mathf.Max(1, society.Farmers / 2);
            int plots = ProductionStructure.All.Count(site => site != null && site.owner == society && site.kind == StructureKind.Parcela);
            if (plots < targetPlots)
            {
                Vector2 offset = Random.insideUnitCircle * Mathf.Max(8f, society.radius * .45f);
                ProductionStructure.Create(society, StructureKind.Parcela, society.RandomSettlementCenter() + new Vector3(offset.x, 0f, offset.y));
                return;
            }
        }

        if (society.ProductionLevel >= 2)
        {
            int targetCorrals = Mathf.Max(1, society.Farmers / 8);
            int currentCorrals = ProductionStructure.All.Count(site => site != null && site.owner == society && site.kind == StructureKind.Corral);
            if (currentCorrals < targetCorrals)
            {
                Vector2 offset = Random.insideUnitCircle * 12f;
                Vector3 corralPosition = society.RandomSettlementCenter() + new Vector3(offset.x, 0f, offset.y);
                ProductionStructure.Create(society, StructureKind.Corral, corralPosition);
                // Si no queda ganado salvaje en el área, se genera un pequeño grupo para iniciar la ganadería.
                bool hasLocalLivestock = ResourceNode.All.Any(resource => resource != null && resource.Available
                    && resource.IsAnimal && society.ContainsPosition(resource.transform.position, 45f));
                if (!hasLocalLivestock)
                {
                    Vector2 animalOffset = Random.insideUnitCircle * 20f;
                    ResourceNode.Create(society.RandomSettlementCenter() + new Vector3(animalOffset.x, 0f, animalOffset.y), Kind.Vaca);
                    animalOffset = Random.insideUnitCircle * 20f;
                    ResourceNode.Create(society.RandomSettlementCenter() + new Vector3(animalOffset.x, 0f, animalOffset.y), Kind.Cerdo);
                }
                PlayerTools.Log(society.name + " construyó un corral de ganado");
                return;
            }
        }

        if (society.ProductionLevel >= 3)
        {
            foreach (ResourceNode zone in ResourceNode.All.Where(resource => resource != null && resource.kind == Kind.Pez
                && resource.Available && society.ContainsPosition(resource.transform.position, 15f)))
            {
                if (zone.FishingPost == null)
                {
                    ProductionStructure.CreateFishingPost(society, zone);
                    break;
                }
            }
        }
    }

    void Mine()
    {
        if (society == null) return;
        if (DayNight.Night)
        {
            if (Has(Trait.Insomnio)) Wander(society.RandomSettlementCenter(), 12f);
            return;
        }

        // Nunca permanece más de 45 s en el mismo yacimiento. El cambio también
        // ocurre antes si el depósito se agota o deja de ser accesible por nivel.
        bool retarget = node == null || !node.Available || !node.IsMineral || !CanMine(node.kind)
            || Time.time - miningNodeSelectedAt >= WorldManager.Balance.maxSecondsOnMiningNode;
        if (retarget)
        {
            previousMiningNode = node;
            node = SelectWeightedMineralNode(previousMiningNode);
            miningNodeSelectedAt = Time.time;
            work = 0f;
        }

        if (node == null)
        {
            Wander(society.RandomSettlementCenter(), 20f);
            return;
        }

        if (!MoveTo(node.transform.position, 1.8f, 4.5f)) { miningNodeSelectedAt = Time.time; return; }
        work += Time.deltaTime * PerformanceMultiplier;
        float miningDuration = WorldManager.Balance.miningSeconds;
        foreach (Trait trait in traits) miningDuration *= WorldManager.Balance.GetTrait(trait).miningTimeMultiplier;
        if (Has(Trait.AmanteNaturaleza)) miningDuration *= 2f;
        miningDuration = Mathf.Max(.2f, miningDuration);
        if (work < miningDuration) return;

        work = 0f;
        Kind minedKind = node.kind;
        float amount = node.Harvest(minedKind == Kind.Diamante ? 1f : 2f);
        if (amount <= .01f)
        {
            previousMiningNode = node;
            node = null;
            miningNodeSelectedAt = 0f;
            return;
        }

        int rounded = Mathf.Max(1, Mathf.FloorToInt(amount));
        ChargeDiplomaticMiningPermit(rounded);
        RecordMineralHarvest(rounded);
        society.AddMineral(minedKind, rounded);
        if (minedKind == Kind.Piedra) stoneMined += rounded;
        else if (minedKind == Kind.Hierro) ironMined += rounded;
        else if (minedKind == Kind.Diamante) diamondMined += rounded; // NUEVO
    }

    ResourceNode SelectWeightedMineralNode(ResourceNode avoid)
    {
        List<ResourceNode> available = ResourceNode.All.Where(resource => resource != null && resource.Available
            && resource.IsMineral && resource.IsCaveDeposit && CanMine(resource.kind) && CanAccessDiplomaticMiningNode(resource)).ToList();
        if (available.Count == 0) return null;

        // Distribución solicitada: nivel 1 solo piedra; nivel 2 60/40; nivel 3 40/40/20.
        int miningTier = MinerLevel + 1;
        float stoneWeight = miningTier >= 3 ? 40f : miningTier == 2 ? 60f : 100f;
        float ironWeight = miningTier >= 3 ? 40f : miningTier == 2 ? 40f : 0f;
        float diamondWeight = miningTier >= 3 ? 20f : 0f;
        if (!available.Any(resource => resource.kind == Kind.Piedra)) stoneWeight = 0f;
        if (!available.Any(resource => resource.kind == Kind.Hierro)) ironWeight = 0f;
        if (!available.Any(resource => resource.kind == Kind.Diamante)) diamondWeight = 0f;

        float total = stoneWeight + ironWeight + diamondWeight;
        if (total <= .01f) return null;
        float roll = Random.value * total;
        Kind chosenKind = Kind.Piedra;
        if (roll < stoneWeight) chosenKind = Kind.Piedra;
        else if (roll < stoneWeight + ironWeight) chosenKind = Kind.Hierro;
        else chosenKind = Kind.Diamante;

        List<ResourceNode> candidates = available.Where(resource => resource.kind == chosenKind).ToList();
        if (candidates.Count > 1 && avoid != null) candidates.Remove(avoid);
        // Aleatorio entre depósitos del mineral elegido para repartir a los mineros
        // y evitar que todos persigan siempre el mismo nodo cercano.
        ResourceNode selected = candidates[Random.Range(0, candidates.Count)];
        RegisterDiplomaticMiningDestination(selected);
        return selected;
    }

    bool CanMine(Kind mineral)
    {
        if (mineral == Kind.Piedra) return true;
        if (mineral == Kind.Hierro) return MinerLevel >= 1;
        if (mineral == Kind.Diamante) return MinerLevel >= 2;
        return false;
    }

    public bool CanHandleWeaponTier(int tier) => role == Role.Minero && MinerLevel >= tier - 1;

    public bool CraftWeaponFor(Unit soldier, int tier)
    {
        if (soldier == null || role != Role.Minero || society == null || soldier.society != society) return false;
        if (tier != soldier.weaponTier + 1 || tier > 3) return false;
        if (!CanHandleWeaponTier(tier) || !society.TrySpendWeaponMaterial(tier)) return false;
        soldier.SetWeaponTier(tier);
        PlayerTools.Log(unitName + " mejoró el arma de " + soldier.unitName + " a nivel " + tier);
        return true;
    }

    // Los soldados buscan a un minero competente cada 180 segundos.
    bool UpdateWeaponUpgrade()
    {
        if (society == null || society.enemies.Count > 0 || society.razeTarget != null)
        {
            upgradeMiner = null;
            upgradeWork = 0f;
            return false;
        }

        if (upgradeMiner != null)
        {
            if (upgradeMiner == null || upgradeMiner.society != society || upgradeMiner.role != Role.Minero)
            {
                upgradeMiner = null;
                return false;
            }
            if (!MoveTo(upgradeMiner.transform.position, 2f, 4.5f)) return true;

            upgradeWork += Time.deltaTime;
            float duration = Has(Trait.ManosVeloces) || upgradeMiner.HasTrait(Trait.ManosVeloces) ? 2.5f : 5f;
            if (upgradeWork < duration) return true;

            upgradeMiner.CraftWeaponFor(this, upgradeTargetTier);
            upgradeMiner = null;
            upgradeWork = 0f;
            return true;
        }

        if (Time.time < nextWeaponAttempt) return false;
        nextWeaponAttempt = Time.time + 180f;
        int desiredTier = Mathf.Min(3, weaponTier + 1);
        if (desiredTier <= weaponTier) return false;

        Unit miner = society.FindMinerForTier(desiredTier);
        if (miner == null) return false;
        upgradeMiner = miner;
        upgradeTargetTier = desiredTier;
        upgradeWork = 0f;
        PlayerTools.Log(unitName + " busca un minero para mejorar su arma");
        return true;
    }

    public void BuildEquipment()
    {
        if (weapons) Destroy(weapons);
        weapons = new GameObject("Armas y armadura");
        weapons.transform.SetParent(transform, false);

        Color weaponColor = weaponTier == 0 ? new Color(.45f, .25f, .12f) :
            weaponTier == 1 ? new Color(.48f, .5f, .52f) :
            weaponTier == 2 ? new Color(.72f, .75f, .78f) : new Color(.25f, .8f, 1f);
        bool knight = weaponTier >= 3;

        if (sword)
            WorldManager.Part(weapons.transform, PrimitiveType.Cube, new Vector3(.7f, 1.7f, .3f),
                new Vector3(.2f, knight ? 2f : 1.4f, .2f), weaponColor);

        if (shield && !Has(Trait.Manco))
            WorldManager.Part(weapons.transform, PrimitiveType.Cube, new Vector3(-.65f, 1.1f, .2f),
                new Vector3(.15f, 1f, .8f), weaponTier == 0 ? new Color(.48f, .28f, .13f) : weaponColor);

        if (bow)
            WorldManager.Part(weapons.transform, PrimitiveType.Cube, new Vector3(0f, 1.4f, -.6f),
                new Vector3(.12f, .8f, .12f), weaponTier >= 3 ? weaponColor : new Color(.6f, .4f, .2f));

        if (mounted)
        {
            Color brown = new Color(.35f, .2f, .1f);
            WorldManager.Part(weapons.transform, PrimitiveType.Cube, new Vector3(0f, .6f, .2f),
                new Vector3(1.1f, .8f, 2.4f), brown);
            WorldManager.Part(weapons.transform, PrimitiveType.Cube, new Vector3(0f, 1.2f, 1.5f),
                new Vector3(.5f, 1f, .6f), brown);
        }

        // La armadura se construye con cubos sobre el torso, hombros, cabeza y piernas.
        // Es visible en TODOS los guerreros cuando el reino desbloquea Guerra nivel 4.
        if (armored)
        {
            Color plate = ArmorColor;
            Color trim = new Color(.78f, .66f, .38f);

            // Coraza frontal y espalda.
            WorldManager.Part(weapons.transform, PrimitiveType.Cube,
                new Vector3(0f, 1.05f, .315f), new Vector3(.76f, .78f, .13f), plate);
            WorldManager.Part(weapons.transform, PrimitiveType.Cube,
                new Vector3(0f, 1.05f, -.315f), new Vector3(.76f, .78f, .13f), plate);

            // Hombreras.
            WorldManager.Part(weapons.transform, PrimitiveType.Cube,
                new Vector3(-.48f, 1.48f, .02f), new Vector3(.32f, .3f, .42f), plate);
            WorldManager.Part(weapons.transform, PrimitiveType.Cube,
                new Vector3(.48f, 1.48f, .02f), new Vector3(.32f, .3f, .42f), plate);

            // Casco cúbico y franja dorada.
            WorldManager.Part(weapons.transform, PrimitiveType.Cube,
                new Vector3(0f, 2.08f, 0f), new Vector3(.7f, .22f, .7f), plate);
            WorldManager.Part(weapons.transform, PrimitiveType.Cube,
                new Vector3(0f, 2.2f, .04f), new Vector3(.48f, .07f, .72f), trim);

            // Grebas.
            WorldManager.Part(weapons.transform, PrimitiveType.Cube,
                new Vector3(-.22f, .32f, .18f), new Vector3(.3f, .38f, .34f), plate);
            WorldManager.Part(weapons.transform, PrimitiveType.Cube,
                new Vector3(.22f, .32f, .18f), new Vector3(.3f, .38f, .34f), plate);
        }

        weapons.SetActive(role == Role.Guerrero);
    }


    void Equip()
    {
        armed = true;
        shield = true && !Has(Trait.Manco); // Manco no puede usar escudo
                                            // Todo soldado comienza como infantería con espada y escudo de madera.
                                            // Las especializaciones se asignan por cupos desde Society, nunca por tiradas repetidas.

        bow = false;
        sword = true;
        mounted = false;
        armored = society != null && society.level >= 2;

        // la vida por partes ya se ajusta en proporción
        BuildEquipment();
    }

    public void RefreshEquipment()
    {
        if (role != Role.Guerrero || !armed) return;

        // Este método SOLO adapta el equipo a las tecnologías disponibles.
        // No tira probabilidades ni promociona soldados aleatoriamente.
        bool canUseBow = society != null && society.level >= 1;
        bool canRide = society != null && society.level >= 3;
        bool hasArmor = society != null && society.level >= 4;

        SetMilitaryProfile(
            bow && canUseBow,
            mounted && canRide,
            hasArmor);
    }

    public void SetWeaponTier(int tier)   // era: void SetWeaponTier(int tier)
    {
        weaponTier = Mathf.Clamp(tier, 0, 3);
        if (armed) BuildEquipment();
    }
    public void SetWeaponLoadout(bool newSword, bool newShield, bool newBow, bool newMounted, bool newArmored)
    {
        if (role != Role.Guerrero) return;

        sword = newSword;
        shield = newShield;
        bow = newBow;
        mounted = newMounted;
        armored = newArmored;
        armed = true;
        manualLoadout = true;   // el reino no volverá a asignarle perfil automático
        // la vida por partes ya se ajusta en proporción
        BuildEquipment();
    }
    void Fight()
    {
        if (society == null || Has(Trait.Pacifista)) return;
        // Resetear bandera cuando termina la guerra (transición guerra -> paz)
        if (society.enemies.Count == 0 && usedHospitalThisWar)
        {
            usedHospitalThisWar = false;
            isSheltered = false;
            fleeingToHome = false;
        }
        if (fleeingToHome)
        {
            // Si la guerra termina mientras se esconde, vuelve al combate
            if (society.enemies.Count == 0)
            {
                fleeingToHome = false;
                isSheltered = false;
                timeHidingInHouse = 0f;
            }
            else
            {
                Vector3 homePos = society.GetHomePosition(this);
                // Huye a máxima velocidad (8f)
                if (!MoveTo(homePos, 1.5f, 8f)) return;

                if (!isSheltered)
                {
                    isSheltered = true;
                    timeHidingInHouse = 0f; // Reinicia el contador al entrar
                    PlayerTools.Log(unitName + " se refugió en su casa para curar sus heridas");
                }
                else
                {
                    timeHidingInHouse += Time.deltaTime; // Cuenta el tiempo mientras está a salvo
                }

                // Solo se cura si ya no tiene heridas activas (sangrado/cortes)
                if (!HasActiveWounds())
                {
                    // Curación lenta mientras está a salvo
                    hp = Mathf.Min(MaxHp, hp + MaxHp * .01f * Time.deltaTime);

                    // Vuelve al combate cuando recupera el 80% de su vida
                    if (hp >= MaxHp * 0.8f)
                    {
                        fleeingToHome = false;
                        isSheltered = false;
                        PlayerTools.Log(unitName + " se recuperó y vuelve al combate");
                    }
                }
                return; // No lucha ni hace nada más mientras huye o está en casa
            }
        }
        if (DayNight.Night && !society.ShouldStayAwake(this))
        {
            if (Has(Trait.Insomnio)) Wander(society.RandomSettlementCenter(), 12f);
            return;
        }

        if (!armed)
        {
            work += Time.deltaTime;
            if (work >= 4f && society.food >= 4f)
            {
                society.food -= 4f;
                work = 0f;
                Equip();
            }
        }

        if (society.razeTarget != null)
        {
            AttackBuildings();
            return;
        }

        if (society.prey)
        {
            if (!MoveTo(society.prey.transform.position, 2.5f, 7f) || cooldown > 0f) return;
            cooldown = AttackInterval(false);
            society.prey.TakeDamage(Damage(false), society, this);
            return;
        }

        if (society.enemies.Count == 0)
        {
            PeaceDuty();
            return;
        }

        training = false;
        Society invasionTarget = society.enemies.FirstOrDefault(pair => pair.Value && pair.Key.Warriors > 0).Key;
        IEnumerable<Unit> foes = All.Where(unit => unit.role == Role.Guerrero && unit.society != null
            && society.enemies.ContainsKey(unit.society) && !unit.IsProtected);
        Unit nearest = foes.OrderBy(unit => (unit.transform.position - transform.position).sqrMagnitude).FirstOrDefault();
        float distance = nearest ? Vector3.Distance(transform.position, nearest.transform.position) : float.MaxValue;

        if (invasionTarget != null && !society.charging)
        {
            if (distance < 10f) society.charging = true;
            else
            {
                MoveTo(society.Slot(this, invasionTarget), .5f);
                return;
            }
        }

        Unit target = nearest;
        bool targetInHome = nearest && society.ContainsPosition(nearest.transform.position);

        if (!targetInHome && distance > (invasionTarget != null ? 55f : 25f))
        {
            if (invasionTarget == null)
            {
                Wander(society.DefensePost(this), 3f);
                return;
            }
            if (!MoveTo(invasionTarget.center, 6f)) return;
        }

        if (target == null) return;
        // NUEVO: Si el enemigo se esconde demasiado tiempo, ¡destruyan su casa para sacarlo!
        if (target != null && target.isSheltered && target.timeHidingInHouse > WorldManager.Balance.maxHidingSecondsBeforeRaze)
        {
            // Buscar la casa más cercana al enemigo escondido
            ProductionStructure hidingHouse = target.society.houses
                .Select(h => h.GetComponent<ProductionStructure>())
                .Where(h => h != null && h.kind == StructureKind.Casa)
                .OrderBy(h => (h.transform.position - target.transform.position).sqrMagnitude)
                .FirstOrDefault();

            if (hidingHouse != null)
            {
                // Ir a la casa y atacarla
                if (!MoveTo(hidingHouse.transform.position, 2.5f, 5f) || cooldown > 0f) return;
                cooldown = AttackInterval(false);

                StructureHealth health = hidingHouse.GetComponent<StructureHealth>();
                if (health != null)
                {
                    health.TakeDamage(Mathf.Max(10f, Damage(false)), society);
                    // Mensaje épico ocasional
                    if (Random.value < 0.05f)
                        PlayerTools.Log($"¡{unitName} está derrumbando la casa de {target.unitName} para sacarlo a la fuerza!");
                }
                return; // No ataca al soldado, ataca la casa
            }
        }

        float targetDistance = Vector3.Distance(transform.position, target.transform.position);
        bool shoot = bow && (!sword || targetDistance > 5f);

        if (!MoveTo(target.transform.position, shoot ? 14f : 2.5f)) return;

        // Mirada fija de 0.25s
        if (stareUntil == 0f)
        {
            stareUntil = Time.time + 0.25f;
            Vector3 dir = target.transform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
            return;
        }

        if (Time.time < stareUntil) return;

        if (cooldown > 0f) return;
        cooldown = AttackInterval(shoot) / Manipulation;
        stareUntil = 0f;
        attackAnimTimer = 0.25f;

        // Sistema de fallo
        if (Random.value < GetMissChance(target, !shoot) + HeadPenalty)
        {
            HitFx.ShowMissText(target.transform.position + Vector3.up * 1.5f);
            return;
        }

        // Impacto
        float finalDamage = Damage(shoot) * society.RangedBoost(shoot);
        target.TakeDamage(finalDamage, society, this);
    }
    public void ResetWarFlags()
    {
        usedHospitalThisWar = false;
        fleeingToHome = false;
        isSheltered = false;
        // Si estaba en un hospital, salir de la lista de pacientes
        foreach (Hospital h in Hospital.All)
            if (h.owner == society) h.RemovePatient(this);
    }
    void AttackBuildings()
    {
        Society targetSociety = society.razeTarget;
        if (targetSociety == null)
        {
            society.razeTarget = null;
            return;
        }

        targetSociety.structures.RemoveAll(structure => structure == null);
        StructureHealth target = targetSociety.structures
            .Where(structure => structure != null)
            .Select(structure => structure.GetComponent<StructureHealth>())
            .Where(health => health != null)
            .OrderBy(health => (health.transform.position - transform.position).sqrMagnitude)
            .FirstOrDefault();

        if (target == null)
        {
            society.razeTarget = null;
            return;
        }

        if (!MoveTo(target.transform.position, 2.5f, 5f) || cooldown > 0f) return;
        cooldown = AttackInterval(false);
        target.TakeDamage(Mathf.Max(10f, Damage(false)), society);
    }

    void TrainOrWander()
    {
        if (training)
        {
            if (Time.time < trainingEndsAt)
            {
                TrainWeapon(Time.deltaTime);
                return;
            }
            training = false;
        }

        if (Time.time >= nextTrainingDecision)
        {
            nextTrainingDecision = Time.time + Random.Range(8f, 18f);
            if (Random.value < .5f)
            {
                training = true;
                trainingBow = bow && (!sword || Random.value < .5f);
                trainingEndsAt = Time.time + Random.Range(10f, 18f);
                return;
            }
        }
        Wander(society.RandomSettlementCenter(), 14f);
    }

    void TrainWeapon(float deltaTime)
    {
        if (trainingBow && bow) bowTrainingSeconds += deltaTime;
        else swordTrainingSeconds += deltaTime;

        if (TotalTrainingSeconds > WorldManager.Balance.trainingSecondsForStrong && !Has(Trait.Fuerte))
        {
            if (Has(Trait.Debil)) ToggleTrait(Trait.Debil);
            ToggleTrait(Trait.Fuerte);
            PlayerTools.Log(unitName + " desarrolló el trait Fuerte gracias al entrenamiento");
        }
    }

    // Los soldados no se curan mientras hay guerra.
    public void Feed()
    {
        if (role != Role.Guerrero || society == null || society.enemies.Count == 0) hp = Mathf.Min(hp + MaxHp * .08f, MaxHp);
    }

    public void Starve(float damage)
    {
        // La llamada ya está bloqueada por Society durante la noche; guardia adicional.
        if (DayNight.Night) return;
        hp -= damage * MaxHp / 100f;
        if (Dead) Die();
    }

    public void TakeDamage(float damage) => TakeDamage(damage, null, null);

    public void TakeDamage(float damage, Society attacker) => TakeDamage(damage, attacker, null);

    public void TakeDamage(float damage, Society attacker, Unit attackerUnit)
    {
        if (IsProtected && attacker != null) return;
        float resolvedDamage = ResolveHit(damage * (Has(Trait.AmanteNaturaleza) ? 1f : 1f / Mathf.Max(.1f, ChildResistanceVariation)), attackerUnit);
        if (resolvedDamage > MaxHp * 0.3f || lastPart == 0)
        {
            RTSCamera cam = Camera.main != null ? Camera.main.GetComponent<RTSCamera>() : null;
            if (cam != null) cam.TriggerShake(0.8f, 0.25f);
        }
        Color plate = ArmorColor;
        if (Dead)
        {
            if (attacker != null && society != null
                && attacker.GetMotivationAgainst(society) == InvasionMotivation.SaquearRecursos
                && Random.value < .35f)
            {
                attacker.CaptureUnit(this);
                return;
            }
            if (attacker != null && society != null && attacker != society) attacker.RegisterKill(attackerUnit, this);
            Die();
        }
        else if (role == Role.Guerrero && society != null && society.enemies.Count > 0
            && hp < MaxHp * .5f && !traits.Contains(Trait.Lisiado))
        {
            ToggleTrait(Trait.Lisiado);
        }
    }

    public void RecoverAfterCapture()
    {
        Stabilize();
        IsSleeping = false;
        upgradeMiner = null;
    }

    public void Die()
    {
        if (!All.Remove(this)) return;
        if (society != null)
        {
            Society oldSociety = society;
            oldSociety.members.Remove(this);
            if (family != null) family.RemoveMember(this);
            society = null;
            oldSociety.AssignRoles();
            oldSociety.PruneFamilies();
        }
        else if (family != null) family.RemoveMember(this);
        Destroy(gameObject);
    }
}