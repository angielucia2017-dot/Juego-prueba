using UnityEngine;

// Movimiento sencillo de los animales dentro de un corral rectangular.
public class CorralAnimal : MonoBehaviour
{
    public Vector2 halfBounds = new Vector2(2f, 2f);
    public float speed = .65f;

    Vector3 destination;
    float nextDestination;

    void Start()
    {
        destination = transform.localPosition;
        ChooseDestination();
    }

    void Update()
    {
        if (Time.time >= nextDestination || (transform.localPosition - destination).sqrMagnitude < .08f)
            ChooseDestination();

        Vector3 next = Vector3.MoveTowards(transform.localPosition, destination, speed * Time.deltaTime);
        Vector3 direction = destination - transform.localPosition;
        if (direction.sqrMagnitude > .01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(new Vector3(direction.x, 0f, direction.z));
            transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRotation, 3f * Time.deltaTime);
        }
        transform.localPosition = next;
    }

    void ChooseDestination()
    {
        destination = new Vector3(Random.Range(-halfBounds.x, halfBounds.x), 0f,
            Random.Range(-halfBounds.y, halfBounds.y));
        nextDestination = Time.time + Random.Range(2f, 5f);
    }
}
