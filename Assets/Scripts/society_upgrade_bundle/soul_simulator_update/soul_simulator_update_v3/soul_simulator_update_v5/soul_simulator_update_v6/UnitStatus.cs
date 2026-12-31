using UnityEngine;

public partial class Unit
{
    int movedFrame;
    string duty = "Patrullando";

    // En paz: entrenar (prioridad si el reino se prepara), patrullar o ayudar donde falte.
    void PeaceDuty()
    {
        if (society.food < society.members.Count) { duty = "Apoyando en la granja"; training = false; Farm(); return; }
        if (society.stone < 20) { duty = "Apoyando en la mina"; training = false; Mine(); return; }

        if (Time.time >= nextTrainingDecision)
        {
            nextTrainingDecision = Time.time + Random.Range(20f, 40f);
            training = armed && Random.value < (society.state == State.Preparando ? .85f : .45f);
            trainingBow = bow && (!sword || Random.value < .5f);
        }
        if (!training)
        {
            duty = "Patrullando";
            Wander(society.RandomSettlementCenter(), society.radius * .8f);
            return;
        }
        duty = trainingBow ? "Entrenando con arco" : "Entrenando con espada";
        transform.Rotate(0f, 200f * Time.deltaTime, 0f);
        if (trainingBow) bowTrainingSeconds += Time.deltaTime;
        else swordTrainingSeconds += Time.deltaTime;
        if (TotalTrainingSeconds >= WorldManager.Balance.trainingSecondsForStrong && !Has(Trait.Fuerte)) ToggleTrait(Trait.Fuerte);
    }

    public string CurrentAction
    {
        get
        {
            bool moving = Time.frameCount - movedFrame <= 1;
            if (IsSleeping) return "Durmiendo";
            if (movingHome) return "Yendo a casa a dormir";
            if (humanMealTrip || humanEating || carriedFoodForDelivery > .01f || humanLeisureActive)
                return HumanityStatus;
            if (fleeingHome) return movingHome ? "Huyendo a casa" : "Refugiado en casa";
            if (society == null) return "Buscando gente para formar un reino";
            if (role == Role.Gobierno) return moving ? "Recorriendo su reino" : "Gobernando";
            if (role == Role.Minero)
            {
                string destination = node == null || !node.Available || !node.IsMineral
                    ? "buscando mineral"
                    : (moving ? "caminando hacia " : "minando ") + node.kind;
                return MiningPolicyLabel + " | " + destination;
            }
            if (role == Role.Granjero)
            {
                if (atPort) return moving ? "Caminando al puerto" : "Pescando en el puerto";
                if (productionSite != null) return (moving ? "Caminando hacia " : "Trabajando en ") + productionSite.kind;
                if (node != null && node.Available)
                    return (moving ? "Caminando hacia " : node.kind == Kind.Pez ? "Pescando en " : "Recolectando ") + node.kind;
                return "Buscando comida";
            }
            if (upgradeMiner != null) return "Mejorando su arma con un minero";
            if (society.razeTarget != null) return "Destruyendo edificios";
            if (society.prey != null) return "Cazando al rey enemigo";
            if (society.enemies.Count == 0) return duty;
            if (cooldown > 0f) return "Luchando";
            return moving ? "Yendo a luchar" : "En guardia";
        }
    }
}
