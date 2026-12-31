using UnityEngine;

// Cámara RTS con modo de seguimiento en tercera persona.
public class RTSCamera : MonoBehaviour
{
    Vector3 pivot;
    float yaw, distance = 140f, height = 115f;

    Transform followTarget;
    Vector3 followVelocity;
    float followDistance = 7.5f;
    float followPitch = 12f;
    public float shakeDuration = 0f;
    public float shakeMagnitude = 0f;
    Vector3 originalPos;
    public bool IsFollowing(Transform target)
    {
        return target != null && followTarget == target;
    }

    public void Follow(Transform target)
    {
        if (target == null) return;

        followTarget = target;
        followVelocity = Vector3.zero;
        yaw = target.eulerAngles.y;
        followPitch = 12f;
        followDistance = 7.5f;

        Vector3 focus = target.position + Vector3.up * Mathf.Max(1.3f, target.localScale.y * 1.2f);
        Quaternion orbit = Quaternion.Euler(followPitch, yaw, 0f);
        transform.position = focus - orbit * Vector3.forward * followDistance;
        transform.rotation = Quaternion.LookRotation(focus - transform.position);
    }
    public void TriggerShake(float magnitude, float duration)
    {
        shakeMagnitude = magnitude;
        shakeDuration = duration;
        originalPos = transform.position;
    }
    public void StopFollowing()
    {
        if (followTarget == null) return;

        pivot = followTarget.position;
        followTarget = null;
        followVelocity = Vector3.zero;
        yaw = transform.eulerAngles.y;
        distance = 24f;
        height = 22f;
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        if (shakeDuration > 0f)
        {
            shakeDuration -= dt;
            transform.position = originalPos + Random.insideUnitSphere * shakeMagnitude;
            if (shakeDuration <= 0f) transform.position = originalPos;
            return; // Salimos para que el shake sea el efecto dominante
        }
        // Modo tercera persona: la cámara orbita y sigue al personaje seleccionado.
        if (followTarget != null)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                StopFollowing();
                return;
            }

            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * 3f;
                followPitch = Mathf.Clamp(followPitch - Input.GetAxis("Mouse Y") * 2f, 5f, 55f);
            }
            if (Input.GetKey(KeyCode.Q)) yaw -= 90f * dt;
            if (Input.GetKey(KeyCode.E)) yaw += 90f * dt;

            followDistance = Mathf.Clamp(followDistance - Input.mouseScrollDelta.y * 1.5f, 3.5f, 14f);

            Vector3 focus = followTarget.position + Vector3.up * Mathf.Max(1.3f, followTarget.localScale.y * 1.2f);
            Quaternion orbit = Quaternion.Euler(followPitch, yaw, 0f);
            Vector3 desiredPosition = focus - orbit * Vector3.forward * followDistance;

            transform.position = Vector3.SmoothDamp(
                transform.position, desiredPosition, ref followVelocity, .08f, Mathf.Infinity, dt);

            Quaternion desiredRotation = Quaternion.LookRotation(focus - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, 12f * dt);
            return;
        }

        // Controles normales de cámara estratégica RTS.
        if (Input.GetKey(KeyCode.Q)) yaw -= 90f * dt;
        if (Input.GetKey(KeyCode.E)) yaw += 90f * dt;
        if (Input.GetMouseButton(1)) yaw += Input.GetAxis("Mouse X") * 3f;
        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) height -= 80f * dt;
        if (Input.GetKey(KeyCode.Space)) height += 80f * dt;
        height = Mathf.Clamp(height, 5f, 250f);

        Vector3 input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
        pivot += Quaternion.Euler(0f, yaw, 0f) * input * distance * .8f * dt;
        pivot.x = Mathf.Clamp(pivot.x, -WorldManager.Half, WorldManager.Half);
        pivot.z = Mathf.Clamp(pivot.z, -WorldManager.Half, WorldManager.Half);
        distance = Mathf.Clamp(distance - Input.mouseScrollDelta.y * 8f, 20f, 300f);

        Vector3 position = pivot - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * distance * .57f
            + Vector3.up * height;
        transform.SetPositionAndRotation(position, Quaternion.LookRotation(pivot - position));
    }
}
