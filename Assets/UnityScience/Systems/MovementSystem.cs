using UnityEngine;

public class MovementSystem
{
    private readonly EntityManager em;

    public MovementSystem(EntityManager em)
    {
        this.em = em;
    }

    public void Update(float dt)
    {
        var positions = em.Positions;
        var velocities = em.Velocities;
        var alive = em.AliveFlags;
        int cap = em.Capacity;

        for (int i = 0; i < cap; i++)
        {
            if (!alive[i]) continue;
            positions[i].x += velocities[i].x * dt;
            positions[i].y += velocities[i].y * dt;
        }
    }
}
