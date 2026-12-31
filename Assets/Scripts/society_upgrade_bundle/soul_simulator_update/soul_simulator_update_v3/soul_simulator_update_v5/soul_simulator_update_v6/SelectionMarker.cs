using UnityEngine;

public static class SelectionMarker
{
    static LineRenderer ring;

    public static void Show(Unit unit)
    {
        if (ring == null) { ring = WorldManager.Line(Color.yellow, .25f); ring.loop = true; ring.positionCount = 32; }
        ring.enabled = unit != null;
        if (unit == null) return;
        RTSCamera view = Camera.main ? Camera.main.GetComponent<RTSCamera>() : null;
        bool followed = view != null && view.IsFollowing(unit.transform);
        float blink = followed ? Mathf.PingPong(Time.unscaledTime * 3f, 1f) : 0f;
        ring.startColor = ring.endColor = Color.Lerp(Color.yellow, Color.cyan, blink);
        ring.widthMultiplier = .25f + blink * .4f;
        float radius = 1.1f * unit.transform.localScale.x + blink * .3f;
        for (int i = 0; i < 32; i++)
        {
            float a = i / 32f * Mathf.PI * 2f;
            ring.SetPosition(i, unit.transform.position + new Vector3(Mathf.Cos(a) * radius, .15f, Mathf.Sin(a) * radius));
        }
    }
}
