using System.Collections.Generic;
using UnityEngine;

// Paseos sociales: ambos personajes interrumpen brevemente su rutina para caminar juntos.
public partial class Unit
{
    Unit socialPartner;
    Vector3 socialDestination;
    float socialActivityUntil;
    bool socialWalking;
    bool socialSolo;

    public bool IsSocialWalking => socialWalking;

    internal void BeginSocialWalk(Unit other, Vector3 destination, float duration)
    {
        if (other == null || other == this) return;
        socialPartner = other;
        socialSolo = false;
        socialDestination = destination;
        socialActivityUntil = Time.time + duration;
        socialWalking = true;
    }

    internal void BeginSocialVisit(Vector3 destination, float duration)
    {
        socialPartner = null;
        socialSolo = true;
        socialDestination = destination;
        socialActivityUntil = Time.time + duration;
        socialWalking = true;
    }

    internal void EndSocialWalk()
    {
        socialWalking = false;
        socialSolo = false;
        socialPartner = null;
    }

    bool SocialActivityRoutine()
    {
        if (!socialWalking) return false;
        if (society == null || society.enemies.Count > 0 || Time.time >= socialActivityUntil
            || (!socialSolo && (socialPartner == null || !socialPartner.socialWalking || socialPartner.society != society)))
        {
            EndSocialWalk();
            return false;
        }

        if (socialSolo)
        {
            MoveTo(socialDestination, 1.8f, 3.1f);
            return true;
        }
        float side = GetInstanceID() < socialPartner.GetInstanceID() ? -1.2f : 1.2f;
        Vector3 offset = Vector3.Cross(Vector3.up, socialDestination - transform.position).normalized * side;
        MoveTo(socialDestination + offset, 1.25f, 3.1f);
        return true;
    }
}

// Visualización de globos de diálogo sobre los personajes.
public partial class SocialSystem
{
    sealed class SpeechBubble
    {
        public string text;
        public float until;
    }

    static readonly Dictionary<Unit, SpeechBubble> bubbles = new Dictionary<Unit, SpeechBubble>();

    public static void ShowSpeech(Unit unit, string text, float duration = 3.2f)
    {
        if (unit == null || string.IsNullOrWhiteSpace(text)) return;
        bubbles[unit] = new SpeechBubble { text = text, until = Time.time + duration };
    }

    public static void TryStartWalk(Unit a, Unit b, bool romantic)
    {
        if (a == null || b == null || a == b || a.society == null || a.society != b.society
            || a.IsSocialWalking || b.IsSocialWalking || a.IsSleeping || b.IsSleeping
            || a.role == Role.Guerrero && a.society.enemies.Count > 0) return;

        SimulationBalance balance = WorldManager.Balance;
        float chance = romantic ? balance.romanticWalkChance : balance.socialWalkChance;
        if (Random.value > chance) return;

        Vector3 middle = (a.transform.position + b.transform.position) * .5f;
        Vector2 direction = Random.insideUnitCircle.normalized * Random.Range(5f, 10f);
        Vector3 destination = middle + new Vector3(direction.x, 0f, direction.y);
        destination.x = Mathf.Clamp(destination.x, -WorldManager.Half + 4f, WorldManager.Half - 4f);
        destination.z = Mathf.Clamp(destination.z, -WorldManager.Half + 4f, WorldManager.Half - 4f);
        float duration = Mathf.Max(8f, balance.socialWalkDuration);
        a.BeginSocialWalk(b, destination, duration);
        b.BeginSocialWalk(a, destination, duration);
        ShowSpeech(a, romantic ? "¿Damos un paseo juntos?" : "Vamos a caminar un rato.");
        ShowSpeech(b, romantic ? "¡Claro, vamos!" : "¡Buena idea!");
    }

    void OnGUI()
    {
        if (Camera.main == null) return;
        foreach (Unit unit in Unit.All.ToArray())
        {
            if (unit == null || !bubbles.TryGetValue(unit, out SpeechBubble bubble)) continue;
            if (Time.time >= bubble.until) { bubbles.Remove(unit); continue; }
            Vector3 screen = Camera.main.WorldToScreenPoint(unit.transform.position + Vector3.up * 3.05f);
            if (screen.z <= 0f) continue;
            float width = Mathf.Clamp(90f + bubble.text.Length * 4.2f, 120f, 250f);
            Rect rect = new Rect(screen.x - width * .5f, Screen.height - screen.y - 38f, width, 34f);
            GUI.color = new Color(1f, 1f, 1f, .96f);
            GUI.Box(rect, bubble.text);
            GUI.color = Color.white;
        }
    }
}
