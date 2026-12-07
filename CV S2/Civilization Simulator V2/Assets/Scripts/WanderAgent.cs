using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Placeholder behaviour: walk to a random point near "home", wait a bit, repeat.
/// Replace or extend this with your real agent logic (needs, jobs, decisions) later.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class WanderAgent : MonoBehaviour
{
    public Vector3 homeCenter;
    public float radius = 20f;
    public Vector2 idleTime = new Vector2(1f, 5f);

    NavMeshAgent agent;
    float waitUntil;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    void Start()
    {
        waitUntil = Time.time + Random.Range(0f, idleTime.y);
    }

    void Update()
    {
        if (!agent.isOnNavMesh || agent.pathPending) return;
        if (agent.remainingDistance > agent.stoppingDistance + 0.3f) return; // still walking
        if (Time.time < waitUntil) return;

        Vector2 offset = Random.insideUnitCircle * radius;
        Vector3 candidate = homeCenter + new Vector3(offset.x, 0f, offset.y);

        NavMeshHit hit;
        if (NavMesh.SamplePosition(candidate, out hit, 12f, NavMesh.AllAreas))
            agent.SetDestination(hit.position);

        waitUntil = Time.time + Random.Range(idleTime.x, idleTime.y);
    }
}