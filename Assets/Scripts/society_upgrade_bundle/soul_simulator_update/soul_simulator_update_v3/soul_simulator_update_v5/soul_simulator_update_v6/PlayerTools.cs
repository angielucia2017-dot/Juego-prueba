using System;
using System.Collections.Generic;
using System.Linq;
using Unity.VisualScripting;
using UnityEngine;

public class PlayerTools : MonoBehaviour
{
    static readonly string[] Tools = { "1 Persona", "2 Crear", "3 Eliminar", "4 Guerra", "5 Paz (50%)", "6 Info" };
    static string message = "Espera a que la gente forme reinos";

    int tool = 5;
    Society inspected;
    Unit selected;
    bool editing;
    Society first;

    Rect infoRect;
    Rect unitRect;
    Rect AnatomyRect => new Rect(Mathf.Min(664f, Screen.width - 236f), Screen.height - 578f, 230f, 302f);
    Rect toolbarRect;
    Rect societyListRect;
    Rect speedRect;
    int characterHudTab;
    Vector2 characterStatsScroll;

    static readonly string[] Builds = { "Bayas", "Piedra", "Hierro", "Diamante", "Casa", "Corral", "Sembrío", "Pesca", "Hospital Pq.", "Hospital Gde.", "Arena Clandestina" };
    int build;
    Rect BuildRect => new Rect(Screen.width - 650f, Screen.height - 62f, 640f, 28f);

    void Build(Vector3 point)
    {
        if (build < 4)
        {
            Kind[] kinds = { Kind.Bayas, Kind.Piedra, Kind.Hierro, Kind.Diamante };
            ResourceNode.Create(point, kinds[build]);
            return;
        }
        if (build == 8 || build == 9)
        {
            Society owner = WorldManager.Societies.FirstOrDefault(society => society.ContainsPosition(point));
            if (owner == null) { Log("Crea los hospitales dentro de un reino"); return; }
            if (!Placement.IsFree(StructureKind.Casa, point)) { Log("No hay espacio"); return; }
            HospitalSize size = build == 8 ? HospitalSize.Pequeno : HospitalSize.Grande;
            float cost = size == HospitalSize.Pequeno ? WorldManager.Balance.smallHospitalCost : WorldManager.Balance.largeHospitalUpgradeCost;
            if (owner.treasuryGold < cost) { Log("Oro insuficiente: necesita " + cost); return; }
            owner.treasuryGold -= cost;
            Hospital.Create(owner, size, point);
            PlayerTools.Log(owner.name + " construyó un hospital " + (size == HospitalSize.Pequeno ? "pequeño" : "grande"));
            return;
        }
        if (build == 10)
        {
            Society owner = WorldManager.Societies.FirstOrDefault(society => society.ContainsPosition(point));
            if (owner == null) { Log("Crea la arena dentro de un reino"); return; }
            if (!Placement.IsFree(StructureKind.Casa, point)) { Log("No hay espacio"); return; }
            if (owner.treasuryGold < 150f) { Log("Oro insuficiente: necesita 150"); return; }
            owner.treasuryGold -= 150f;
            ClandestineArena.Create(owner, point);
            PlayerTools.Log(owner.name + " construyó una arena clandestina");
            return;
        }
        StructureKind kind = build == 4 ? StructureKind.Casa : build == 5 ? StructureKind.Corral
            : build == 6 ? StructureKind.Parcela : StructureKind.PuestoPesca;
        Society owner2 = WorldManager.Societies.FirstOrDefault(society => society.ContainsPosition(point));
        if (owner2 == null) { Log("Crea las estructuras dentro de un reino"); return; }
        if (!Placement.IsFree(kind, point)) { Log("No hay espacio: se solapa con otra estructura"); return; }
        if (kind == StructureKind.PuestoPesca) ProductionStructure.CreateFishingPost(owner2, ResourceNode.Create(point, Kind.Pez));
        else ProductionStructure.Create(owner2, kind, point);
    }

    static readonly float[] SpeedOptions = { 1f, 4f, 8f, 20f };
    int speedIndex = 0;

    public static void Log(string text) => message = text;

    void Update()
    {
        SelectionMarker.Show(selected);
        for (int i = 0; i < Tools.Length; i++)
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) { tool = i; first = null; }
        if (Input.GetKeyDown(KeyCode.F))
        {
            speedIndex = (speedIndex + 1) % SpeedOptions.Length;
            Time.timeScale = SpeedOptions[speedIndex];
        }

        if (!Input.GetMouseButtonDown(0)) return;

        Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
        UpdatePanelRects();

        if (toolbarRect.Contains(mouse) || infoRect.Contains(mouse) || unitRect.Contains(mouse) || (selected != null && AnatomyRect.Contains(mouse))
            || societyListRect.Contains(mouse) || speedRect.Contains(mouse)
            || DiplomacyHUD.ConsumesScreenPoint(mouse)
            || (tool == 1 && BuildRect.Contains(mouse))) return;

        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (tool == 5)
        {
            selected = Unit.All
                .Where(unit => unit != null && Vector3.Cross(ray.direction, unit.Middle - ray.origin).magnitude
                    < 1.3f * unit.transform.localScale.x)
                .OrderBy(unit => (unit.Middle - ray.origin).sqrMagnitude)
                .FirstOrDefault();
            editing = false;
            if (selected) return;
        }

        if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float enter)) return;
        Vector3 point = ray.GetPoint(enter);
        if (Mathf.Abs(point.x) > WorldManager.Half || Mathf.Abs(point.z) > WorldManager.Half) return;

        if (tool == 0)
        {
            int count = Input.GetKey(KeyCode.LeftShift) ? 5 : 1;
            for (int i = 0; i < count; i++)
            {
                Vector2 offset = count > 1 ? UnityEngine.Random.insideUnitCircle * 3f : Vector2.zero;
                Unit.Create(point + new Vector3(offset.x, 0f, offset.y));
            }
        }
        else if (tool == 5)
        {
            inspected = WorldManager.Societies.OrderBy(society => Vector3.Distance(society.center, point))
                .FirstOrDefault(society => society.ContainsPosition(point));
        }
        else if (tool == 1)
        {
            Build(point);
        }
        else if (tool == 2)
        {
            Unit nearestUnit = Unit.All.Where(unit => unit != null)
                .OrderBy(unit => (unit.transform.position - point).sqrMagnitude).FirstOrDefault();
            if (nearestUnit != null && Vector3.Distance(nearestUnit.transform.position, point) < 3f)
            {
                nearestUnit.Die();
                return;
            }
            ResourceNode node = ResourceNode.All.FirstOrDefault(resource => resource != null
                && Vector3.Distance(resource.transform.position, point) < 3f);
            if (node != null) node.Remove();
        }
        else
        {
            Society clicked = WorldManager.Societies.OrderBy(society => Vector3.Distance(society.center, point))
                .FirstOrDefault(society => society.ContainsPosition(point));
            if (clicked == null) return;

            if (first == null || !WorldManager.Societies.Contains(first))
            {
                first = clicked;
                Log(first.name + " elegido. Ahora haz clic en otro reino");
            }
            else if (clicked != first)
            {
                if (tool == 3) first.DeclareWar(clicked, true, InvasionMotivation.InvadirReino, DayNight.Night);
                else first.RequestPeace(clicked);
                first = null;
            }
        }
    }

    void UpdatePanelRects()
    {
        infoRect = inspected != null && WorldManager.Societies.Contains(inspected)
            ? new Rect(Mathf.Max(0f, Screen.width - 360f), 42f, 350f, 630f)
            : new Rect(-1000f, -1000f, 1f, 1f);

        float unitHeight = editing ? Mathf.Min(700f, Screen.height - 70f) : 405f;
        float unitWidth = editing ? 730f : 330f;
        unitRect = selected != null
            ? new Rect(8f, Screen.height - 570f - 8f, 650f, 570f)
            : new Rect(-1000f, -1000f, 1f, 1f);

        toolbarRect = new Rect(0f, 0f, 555f, 42f);
        speedRect = new Rect(Screen.width - 270f, 0f, 270f, 42f);
        float listHeight = Mathf.Min(27f * WorldManager.Societies.Count + 8f, Screen.height - 100f);
        societyListRect = new Rect(5f, 42f, 655f, listHeight);
    }

    void DrawInfo(Society s)
    {
        float x = Mathf.Max(0f, Screen.width - 360f), row = 70f;
        GUI.Box(new Rect(x, 42f, 350f, 630f), s.name + " - " + s.gov);
        void Line(string text) { GUI.Label(new Rect(x + 12f, row, 330f, 20f), text); row += 20f; }
        Line($"Población {s.members.Count}/{s.HousingCapacity} | Guerreros {s.Warriors} | Granjeros {s.Farmers} | Mineros {s.Miners}");
        Line($"Fruta {s.pantry[0]:0} | carne {s.pantry[1]:0} | pez {s.pantry[2]:0} | pan {s.pantry[3]:0}");
        Line($"Producción {s.food:0} | piedra {s.stone} | hierro {s.iron} | diam. {s.diamond}");
        Line($"Oro estado {s.treasuryGold:0} | familias {s.FamilyGold:0}");
        Line("Estrategia: " + (s.enemies.Count == 0 ? "en paz" : s.StrategyName));
        string[][] unlocks =
        {
    new[] { "Arqueros", "Formaciones y Armaduras", "Caballería", "Hospitales" },
    new[] { "Agricultura", "Ganadería (+5 comida/s)", "Pesquería (+30% velocidad)" },
    new[] { "Paz +20%, muros", "Oro x1.25, cañones", "Muros fuertes" }
};
        for (int b = 0; b < 3; b++)
        {
            row += 6f;
            Line($"{Society.Branches[b].ToUpper()}  nivel {s.Skill(b)}/{Society.MaxSkill(b)}");
            for (int i = 0; i < unlocks[b].Length; i++)
                Line((i < s.Skill(b) ? "[X] " : "[  ] ") + unlocks[b][i]);
            Line("Siguiente: " + s.CostText(b));
            if (GUI.Button(new Rect(x + 250f, row - 60f, 40f, 24f), "-")) s.SetSkill(b, s.Skill(b) - 1);
            if (GUI.Button(new Rect(x + 295f, row - 60f, 40f, 24f), "+")) s.SetSkill(b, s.Skill(b) + 1);
        }
        if (GUI.Button(new Rect(x + 12f, 640f, 220f, 26f), s.armamentFrozen ? "Reanudar progreso" : "Congelar progreso"))
            s.armamentFrozen = !s.armamentFrozen;
        if (GUI.Button(new Rect(x + 238f, 640f, 100f, 26f), "Cerrar")) inspected = null;
    }

    void DrawUnit(Unit unit)
    {
        AnatomyHud.Draw(unit, AnatomyRect);
        const float x = 8f;
        const float panelWidth = 650f;
        const float panelHeight = 570f;
        float y = Screen.height - panelHeight - 8f;
        GUI.Box(new Rect(x, y, panelWidth, panelHeight), unit.unitName + " | " + unit.role + (unit.MentalLabel != null ? " | " + unit.MentalLabel : ""));

        characterHudTab = GUI.Toolbar(new Rect(x + 12f, y + 25f, 462f, 28f),
            characterHudTab, new[] { "Estadísticas", "Atributos", "Estado", "Social" });

        // Conserva la función de cámara de seguimiento que ya tenía el proyecto.
        RTSCamera cameraController = Camera.main != null ? Camera.main.GetComponent<RTSCamera>() : null;
        bool followingThisUnit = cameraController != null && cameraController.IsFollowing(unit.transform);
        if (GUI.Button(new Rect(x + 485f, y + 25f, 150f, 28f),
            followingThisUnit ? "Dejar de seguir" : "Seguir personaje"))
        {
            if (cameraController == null) PlayerTools.Log("No se encontró RTSCamera en la cámara principal");
            else if (followingThisUnit) cameraController.StopFollowing();
            else cameraController.Follow(unit.transform);
        }

        if (characterHudTab == 0)
        {
            characterStatsScroll = GUI.BeginScrollView(
                new Rect(x + 12f, y + 60f, panelWidth - 24f, panelHeight - 72f),
                characterStatsScroll, new Rect(0f, 0f, 610f, 760f));

            GUI.Label(new Rect(12f, 5f, 420f, 22f), $"Salud: {unit.Hp:0}/{unit.MaxHp:0} · sangre {unit.BloodPercent:0}% · dolor {unit.PainPercent:0}%" + (unit.Downed ? " · INCAPACITADO" : ""));
            GUI.Label(new Rect(12f, 30f, 280f, 22f), $"Velocidad: {unit.SpeedBonus:0.0}");
            GUI.Label(new Rect(12f, 55f, 280f, 22f), "Ataque: " + (unit.IsArcher ? $"Arco {unit.Damage(true):0.#}" : $"Cuerpo a cuerpo {unit.Damage(false):0.#}"));
            GUI.Label(new Rect(12f, 80f, 280f, 22f), "Herramientas: " + unit.ToolsText);
            GUI.Label(new Rect(12f, 105f, 280f, 22f), $"Total farmeado: {unit.TotalResourcesGathered:0.0}");
            GUI.Label(new Rect(12f, 130f, 280f, 22f), $"Comida recolectada: {unit.FoodHarvested:0.0}");
            GUI.Label(new Rect(12f, 155f, 280f, 22f), $"Asesinatos: {unit.PersonalKills}");
            GUI.Label(new Rect(12f, 180f, 280f, 22f), $"Hijos: {unit.ChildrenHad}");
            GUI.Label(new Rect(12f, 205f, 280f, 22f), $"Tiempo vivo: {unit.AliveSeconds:0} segundos");
            GUI.Label(new Rect(12f, 230f, 280f, 22f), "Familia: " + (unit.family != null ? unit.family.Name : "Sin familia"));
            GUI.Label(new Rect(12f, 255f, 580f, 22f), "Inventario: " + unit.PersonalInventoryText);

            if (unit.role == Role.Guerrero)
            {
                GUI.Label(new Rect(315f, 5f, 280f, 22f), $"Maestría espada: {unit.SwordMastery:0.0}");
                GUI.Label(new Rect(315f, 30f, 280f, 22f), $"Maestría arco: {unit.BowMastery:0.0}");
                GUI.Label(new Rect(315f, 55f, 280f, 22f), $"Entrenamiento: {unit.TotalTrainingSeconds:0} s");
                GUI.Label(new Rect(315f, 80f, 280f, 22f), $"Arma nivel: {unit.weaponTier}/3");
            }
            if (unit.role == Role.Minero)
            {
                GUI.Label(new Rect(315f, 5f, 280f, 22f), $"Nivel minero: {unit.MinerLevel}/2");
                GUI.Label(new Rect(315f, 30f, 280f, 40f),
                    $"Piedra: {unit.StoneMined:0} | Hierro: {unit.IronMined:0}\nDiamante: {unit.DiamondMined:0}");
            }
            if (GUI.Button(new Rect(12f, 290f, 290f, 28f), editing ? "Cerrar editor de estadísticas" : "Modificar estadísticas base"))
                editing = !editing;

            if (editing)
            {
                GUI.Label(new Rect(12f, 325f, 580f, 20f), "EDITAR VALORES INDIVIDUALES");
                float sy = 350f;
                DrawStatSlider("Vida máxima", unit.MaxHp, 10f, 2000f, sy, value => unit.SetEditableMaxHp(value)); sy += 34f;
                DrawStatSlider("Vida actual", unit.Hp, 1f, Mathf.Max(10f, unit.MaxHp), sy, value => unit.SetEditableCurrentHp(value)); sy += 34f;
                DrawStatSlider("Consumo de comida", unit.FoodNeed, .1f, 5f, sy, value => unit.SetEditableFoodNeed(value)); sy += 34f;
                DrawStatSlider("Velocidad bonus", unit.SpeedBonus, -5f, 20f, sy, value => unit.SetEditableSpeedBonus(value)); sy += 34f;
                if (unit.role == Role.Guerrero)
                {
                    DrawStatSlider("Daño espada", unit.Damage(false), 1f, 150f, sy, value => unit.SetEditableSwordDamage(value)); sy += 34f;
                    DrawStatSlider("Daño arco", unit.Damage(true), 1f, 150f, sy, value => unit.SetEditableBowDamage(value)); sy += 34f;
                    DrawStatSlider("Intervalo espada", unit.AttackInterval(false), .1f, 3f,
                        sy, value => unit.SetEditableAttackIntervalMultiplier(false, value / Mathf.Max(.05f, WorldManager.Balance.meleeAttackInterval))); sy += 34f;
                    DrawStatSlider("Intervalo arco", unit.AttackInterval(true), .1f, 3f,
                        sy, value => unit.SetEditableAttackIntervalMultiplier(true, value / Mathf.Max(.05f, WorldManager.Balance.bowAttackInterval)));
                    GUI.Label(new Rect(315f, 110f, 280f, 22f), "--- MODIFICAR EQUIPO ---");
                    float eqY = 135f;

                    bool newSword = GUI.Toggle(new Rect(315f, eqY, 130f, 22f), unit.HasSword, "Espada");
                    bool newShield = GUI.Toggle(new Rect(450f, eqY, 130f, 22f), unit.HasShield, "Escudo");
                    eqY += 25f;
                    bool newBow = GUI.Toggle(new Rect(315f, eqY, 130f, 22f), unit.HasBow, "Arco");
                    bool newMounted = GUI.Toggle(new Rect(450f, eqY, 130f, 22f), unit.IsMounted, "Caballo");
                    eqY += 25f;
                    bool newArmored = GUI.Toggle(new Rect(315f, eqY, 130f, 22f), unit.HasArmor, "Armadura");

                    if (newSword != unit.HasSword || newShield != unit.HasShield || newBow != unit.HasBow
                        || newMounted != unit.IsMounted || newArmored != unit.HasArmor)
                        unit.SetWeaponLoadout(newSword, newShield, newBow, newMounted, newArmored);

                    eqY += 30f;
                    GUI.Label(new Rect(315f, eqY, 100f, 22f), "Nivel Arma:");
                    int newTier = (int)GUI.HorizontalSlider(new Rect(385f, eqY + 4f, 180f, 16f), unit.weaponTier, 0, 3);
                    if (newTier != unit.weaponTier) unit.SetWeaponTier(newTier);
                }
                if (GUI.Button(new Rect(12f, 640f, 290f, 28f), "Restablecer valores personalizados"))
                    unit.ResetEditableStats();
            }

            GUI.EndScrollView();
        }
        else if (characterHudTab == 3) unit.DrawSocial(new Rect(x + 18f, y + 62f, 612f, panelHeight - 74f));
        else if (characterHudTab == 1)
        {
            GUI.Label(new Rect(x + 18f, y + 62f, 610f, 22f), $"Traits actuales: {unit.traits.Count} | Pulsa un rasgo para activarlo o quitarlo");
            System.Array allTraits = System.Enum.GetValues(typeof(Trait));
            float startY = y + 92f;
            float rowHeight = 49f;
            int half = Mathf.CeilToInt(allTraits.Length / 2f);
            for (int i = 0; i < allTraits.Length; i++)
            {
                Trait trait = (Trait)allTraits.GetValue(i);
                int column = i < half ? 0 : 1;
                int row = i < half ? i : i - half;
                float bx = x + 16f + column * 315f;
                float by = startY + row * rowHeight;
                bool active = unit.traits.Contains(trait);
                if (GUI.Button(new Rect(bx, by, 145f, 23f), (active ? "[X] " : "[ ] ") + trait))
                    unit.ToggleTrait(trait);
                GUI.Label(new Rect(bx, by + 24f, 300f, 22f), Unit.TraitDescription(trait));
            }
        }
        else
        {
            GUI.Label(new Rect(x + 18f, y + 66f, 300f, 22f), $"Felicidad: {unit.Happiness:0}%");
            GUI.color = unit.Happiness >= 65f ? Color.green : unit.Happiness >= 35f ? Color.yellow : Color.red;
            GUI.DrawTexture(new Rect(x + 18f, y + 91f, 600f, 18f), Texture2D.whiteTexture);
            GUI.color = new Color(.18f, .18f, .18f, 1f);
            GUI.DrawTexture(new Rect(x + 18f + 600f * Mathf.Clamp01(unit.Happiness / 100f), y + 91f,
                600f * (1f - Mathf.Clamp01(unit.Happiness / 100f)), 18f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.Label(new Rect(x + 18f, y + 125f, 600f, 22f), $"Hambre: {unit.Hunger:0}/100");
            GUI.Label(new Rect(x + 18f, y + 150f, 600f, 22f), "Comida favorita: " + unit.FavoriteFoodName + " | Pasatiempo favorito: " + unit.FavoriteLeisureName);
            GUI.Label(new Rect(x + 18f, y + 175f, 600f, 22f), $"Raciones en inventario: {unit.FoodInventoryCount:0}");
            GUI.Label(new Rect(x + 18f, y + 200f, 600f, 22f), "Estado actual: " + (unit.MentalLabel ?? unit.HumanityStatus));
            GUI.Label(new Rect(x + 18f, y + 225f, 600f, 22f), $"Jornada: {unit.DailyWorkSeconds:0}/{unit.DailyWorkRequiredSeconds:0} segundos");
            GUI.Label(new Rect(x + 18f, y + 250f, 600f, 22f), "Familia: " + (unit.family != null ? unit.family.Name : "Sin familia"));
            GUI.Label(new Rect(x + 18f, y + 275f, 600f, 22f), "Ocio: comedor, teatro, música o conversación");
            GUI.Label(new Rect(x + 18f, y + 305f, 600f, 22f), unit.Happiness < 50f
                ? "Está infeliz: sus atributos físicos sufren un debuff temporal."
                : "Estado emocional estable: rendimiento normal.");
            if (unit.society != null)
                GUI.Label(new Rect(x + 18f, y + 335f, 610f, 45f), "Reservas del comedor: " + unit.society.CitizenFoodStockText);
        }
    }


    void DrawStatSlider(string label, float value, float min, float max, float y, Action<float> setter)
    {
        GUI.Label(new Rect(26f, y, 285f, 15f), label + ": " + value.ToString("0.0"));
        float newValue = GUI.HorizontalSlider(new Rect(26f, y + 14f, 285f, 13f), value, min, max);
        if (Mathf.Abs(newValue - value) > .001f) setter(newValue);
    }

    void OnGUI()
    {
        int selectedTool = GUI.Toolbar(new Rect(10f, 8f, 540f, 28f), tool, Tools);
        if (selectedTool != tool)
        {
            tool = selectedTool;
            first = null;
        }

        GUI.Box(new Rect(560f, 8f, Mathf.Max(120f, Screen.width - 950f), 28f), message);
        GUI.Box(new Rect(Screen.width - 390f, 8f, 116f, 28f), DayNight.ClockText);
        GUI.Box(new Rect(Screen.width - 270f, 8f, 55f, 28f), "Vel.");
        for (int i = 0; i < SpeedOptions.Length; i++)
        {
            float buttonX = Screen.width - 212f + i * 51f;
            if (GUI.Button(new Rect(buttonX, 8f, 48f, 28f), "x" + SpeedOptions[i].ToString("0")))
            {
                speedIndex = i;
                Time.timeScale = SpeedOptions[i];
            }
        }

        if (tool == 1) build = GUI.Toolbar(BuildRect, build, Builds);

        float y = 46f;
        foreach (Society society in WorldManager.Societies.OrderByDescending(item => item.TotalGold))
        {
            GUI.color = society.color;
            string wars = society.enemies.Count == 0
                ? "en paz"
                : "vs " + string.Join(", ", society.enemies.Keys.Select(enemy => enemy.name));
            GUI.Box(new Rect(10f, y, 640f, 24f),
                $"{society.name} [{society.gov}] G{society.level} F{society.farm} D{society.dip} {society.state}: " +
                $"{society.members.Count} pers | {society.Farmers} granj | {society.Miners} min | " +
                $"{society.Warriors} guerr | prod {society.food:0} | oro {society.treasuryGold:0} | {wars}");
            y += 27f;

            Vector3 screen = Camera.main.WorldToScreenPoint(society.center + Vector3.up * 6f);
            if (screen.z > 0f) GUI.Box(new Rect(screen.x - 45f, Screen.height - screen.y, 90f, 22f), society.name);
        }

        GUI.color = Color.white;
        if (inspected != null && WorldManager.Societies.Contains(inspected)) DrawInfo(inspected);
        if (selected != null) DrawUnit(selected);
        GUI.Label(new Rect(10f, Screen.height - 26f, 1150f, 22f),
            "WASD mover | Rueda zoom | Q/E girar | Ctrl/Espacio bajar/subir | F cambia x1/x4/x8/x20 | Shift+clic: 5 personas");
    }
}