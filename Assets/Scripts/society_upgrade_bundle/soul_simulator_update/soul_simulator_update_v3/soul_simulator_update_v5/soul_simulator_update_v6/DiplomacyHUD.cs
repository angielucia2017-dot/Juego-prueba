using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// HUD flotante de relaciones, regalos, comercio y permisos territoriales.
public class DiplomacyHUD : MonoBehaviour
{
    static DiplomacyHUD instance;
    Rect windowRect;
    Vector2 scroll;
    int sourceIndex;
    bool visible = true;

    void Awake()
    {
        instance = this;
        windowRect = new Rect(Mathf.Max(10f, Screen.width - 405f), 48f, 390f, 430f);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    public static bool ConsumesScreenPoint(Vector2 point)
    {
        return instance != null && instance.visible && instance.windowRect.Contains(point);
    }

    void OnGUI()
    {
        Rect toggleRect = new Rect(Screen.width - 142f, 42f, 132f, 27f);
        if (GUI.Button(toggleRect, visible ? "Ocultar diplomacia" : "Diplomacia")) visible = !visible;
        if (!visible) return;

        windowRect.x = Mathf.Clamp(windowRect.x, 0f, Mathf.Max(0f, Screen.width - windowRect.width));
        windowRect.y = Mathf.Clamp(windowRect.y, 70f, Mathf.Max(70f, Screen.height - 100f));
        windowRect = GUI.Window(781241, windowRect, DrawWindow, "Relaciones diplomáticas");
    }

    void DrawWindow(int id)
    {
        List<Society> kingdoms = WorldManager.Societies.Where(society => society != null).ToList();
        if (kingdoms.Count < 2)
        {
            GUILayout.Label("Se necesitan al menos dos reinos.");
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 22f));
            return;
        }

        sourceIndex = Mathf.Clamp(sourceIndex, 0, kingdoms.Count - 1);
        Society source = kingdoms[sourceIndex];
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("◀ Reino emisor", GUILayout.Width(115f))) sourceIndex = (sourceIndex - 1 + kingdoms.Count) % kingdoms.Count;
        GUILayout.Label(source.name + " [" + source.gov + "]");
        if (GUILayout.Button("▶", GUILayout.Width(32f))) sourceIndex = (sourceIndex + 1) % kingdoms.Count;
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button(source.IsClosedKingdom ? "Abrir comercio" : "Cerrar comercio"))
            source.SetClosedKingdom(!source.IsClosedKingdom);
        if (GUILayout.Button(source.IsTerritorial ? "No territorial" : "Territorial"))
            source.SetTerritorial(!source.IsTerritorial);
        GUILayout.EndHorizontal();
        if (GUILayout.Button(source.AllowsForeignMiners ? "Denegar mineros extranjeros" : "Permitir mineros extranjeros"))
            source.SetForeignMinerAccess(!source.AllowsForeignMiners);

        GUILayout.Label("Relaciones: amistad >50 | enemistad ≤-60 | comercio +10 | regalo +30");
        scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(300f));
        foreach (Society target in kingdoms)
        {
            if (target == source) continue;
            float relation = source.RelationshipWith(target);
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(target.name + " | " + relation.ToString("+0.0;-0.0;0.0") + " | " + source.RelationshipLabel(target));
            GUILayout.Label((target.IsClosedKingdom ? "Cerrado al comercio" : target.AcceptsTrade ? "Acepta comercio" : "No suele comerciar")
                + " | " + (target.IsTerritorial ? "Territorial" : "No territorial")
                + " | " + (target.AllowsForeignMiners ? "Permite mineros" : "No permite mineros"));

            GUILayout.BeginHorizontal();
            GiftButton(source, target, DiplomaticGiftKind.Piedra, "Regalar piedra");
            GiftButton(source, target, DiplomaticGiftKind.Hierro, "Regalar hierro");
            GiftButton(source, target, DiplomaticGiftKind.Diamante, "Regalar diamante");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GiftButton(source, target, DiplomaticGiftKind.Comida, "Regalar comida");
            GiftButton(source, target, DiplomaticGiftKind.Oro, "Regalar oro");
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("D ↔ 20 H"))
                if (!source.TryTradeDiamondForIron(target) && !target.TryTradeDiamondForIron(source)) PlayerTools.Log("No hay inventario suficiente o alguno no acepta comercio");
            if (GUILayout.Button("D ↔ 100 P"))
                if (!source.TryTradeDiamondForStone(target) && !target.TryTradeDiamondForStone(source)) PlayerTools.Log("No hay inventario suficiente o alguno no acepta comercio");
            if (GUILayout.Button("H ↔ 5 P"))
                if (!source.TryTradeIronForStone(target) && !target.TryTradeIronForStone(source)) PlayerTools.Log("No hay inventario suficiente o alguno no acepta comercio");
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }
        GUILayout.EndScrollView();
        GUI.DragWindow(new Rect(0f, 0f, 10000f, 22f));
    }

    static void GiftButton(Society sender, Society receiver, DiplomaticGiftKind kind, string label)
    {
        if (GUILayout.Button(label))
            if (!sender.GiveGift(receiver, kind)) PlayerTools.Log(sender.name + " no tiene suficiente " + kind + " para regalar");
    }
}
