using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyPatrol : MonoBehaviour
{
    [SerializeField] private GameObject alertIndicator;
    [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("alertSoundObject")]
    [Tooltip("Assign the alert AudioSource, outside the blinking icon. Multiple guards can share it.")]
    private AudioSource alertSoundSource;
    [SerializeField] private GameObject stunStars;

    [SerializeField] private Transform pointA;
    [SerializeField] private Transform pointB;
    [SerializeField] private Transform player;
    [SerializeField, Tooltip("Solid collider layers that block vision, checked both before detection and during a chase.")]
    private LayerMask sightMask;

    [SerializeField] private float patrolSpeed = 1.5f;
    [SerializeField] private float chaseSpeed = 3f;
    [SerializeField, Min(0f)] private float sightDistance = 6f;
    [SerializeField, Tooltip("Must exceed Sight Distance so the enemy cannot detect and give up on alternate checks.")]
    private float giveUpDistance = 10f;
    private Transform viewCamera;

    public bool IsStunned { get; private set; }

    private static readonly HashSet<EnemyPatrol> alertSoundUsers = new HashSet<EnemyPatrol>();

    private NavMeshAgent patrolAgent;
    private Animator[] guardAnimators;
    private Rigidbody guardBody;
    private Coroutine stunRoutine;
    private bool wasAgentStopped;
    private bool[] wereAnimatorsEnabled;
    private bool wasBodyKinematic;
    private bool isAlerted;
    private bool wasAlertedBeforeStun;
    private bool restoreAgentStop;

    private float GiveUpRange => Mathf.Max(giveUpDistance, sightDistance + 0.5f);

    private void OnValidate()
    {
        sightDistance = Mathf.Max(0f, sightDistance);
        giveUpDistance = GiveUpRange;
    }

    private void Awake()
    {
        patrolAgent = GetComponent<NavMeshAgent>();
        // Freeze character animation, while the stars and their timer keep running.
        var characterAnimators = new List<Animator>();
        foreach (Animator animator in GetComponentsInChildren<Animator>(true))
        {
            if (stunStars == null || !animator.transform.IsChildOf(stunStars.transform))
                characterAnimators.Add(animator);
        }
        guardAnimators = characterAnimators.ToArray();
        wereAnimatorsEnabled = new bool[guardAnimators.Length];
        guardBody = GetComponent<Rigidbody>();

        if (stunStars != null)
            stunStars.SetActive(false);

        SetAlertSound(false);
    }

    private void OnEnable()
    {
        RestoreAgentStop();
        SetAlertSound(isAlerted && !IsStunned);
    }

    private void OnDisable()
    {
        SetAlertSound(false);

        if (!IsStunned)
            return;

        if (stunRoutine != null)
            StopCoroutine(stunRoutine);

        RecoverFromStun();
    }

    public void Stun(float duration)
    {
        if (!isActiveAndEnabled)
            return;

        if (!IsStunned)
        {
            IsStunned = true;
            wasAgentStopped = patrolAgent.isActiveAndEnabled &&
                              patrolAgent.isOnNavMesh && patrolAgent.isStopped;
            if (patrolAgent.isActiveAndEnabled && patrolAgent.isOnNavMesh)
            {
                patrolAgent.isStopped = true;
                patrolAgent.velocity = Vector3.zero;
            }

            if (guardBody != null)
            {
                wasBodyKinematic = guardBody.isKinematic;
                if (!guardBody.isKinematic)
                {
                    guardBody.linearVelocity = Vector3.zero;
                    guardBody.angularVelocity = Vector3.zero;
                    guardBody.isKinematic = true;
                }
            }

            for (int i = 0; i < guardAnimators.Length; i++)
            {
                if (guardAnimators[i] == null)
                    continue;

                wereAnimatorsEnabled[i] = guardAnimators[i].enabled;
                guardAnimators[i].enabled = false;
            }

            wasAlertedBeforeStun = isAlerted;
            ShowAlert(false);
        }

        if (stunStars != null)
        {
            stunStars.SetActive(true);
            foreach (Animator effectAnimator in stunStars.GetComponentsInChildren<Animator>(true))
            {
                effectAnimator.gameObject.SetActive(true);
                effectAnimator.enabled = true;
                if (effectAnimator.runtimeAnimatorController != null)
                    effectAnimator.Play(0, 0, 0f);
            }
            foreach (ParticleSystem stars in stunStars.GetComponentsInChildren<ParticleSystem>())
                stars.Play(true);
        }

        // Another bomb refreshes the stun instead of restoring a guard too early.
        if (stunRoutine != null)
            StopCoroutine(stunRoutine);
        stunRoutine = StartCoroutine(RecoverAfter(Mathf.Max(0.1f, duration)));
    }

    private IEnumerator RecoverAfter(float duration)
    {
        yield return new WaitForSeconds(duration);
        RecoverFromStun();
    }

    private void RecoverFromStun()
    {
        IsStunned = false;
        stunRoutine = null;
        restoreAgentStop = true;
        RestoreAgentStop();

        if (guardBody != null)
            guardBody.isKinematic = wasBodyKinematic;
        for (int i = 0; i < guardAnimators.Length; i++)
        {
            if (guardAnimators[i] != null)
                guardAnimators[i].enabled = wereAnimatorsEnabled[i];
        }
        if (stunStars != null)
        {
            foreach (ParticleSystem stars in stunStars.GetComponentsInChildren<ParticleSystem>())
                stars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            stunStars.SetActive(false);
        }

        ShowAlert(wasAlertedBeforeStun && HasLineOfSightToPlayer());
    }

    private void RestoreAgentStop()
    {
        if (restoreAgentStop && patrolAgent != null &&
            patrolAgent.isActiveAndEnabled && patrolAgent.isOnNavMesh)
        {
            patrolAgent.isStopped = wasAgentStopped;
            restoreAgentStop = false;
        }
    }
    
//     private void Awake()
// {
//     if (Camera.main != null)
//         viewCamera = Camera.main.transform;

//     ShowAlert(false);
// }
private void LateUpdate()
{
    // Keep the icon facing the camera as the enemy turns.
    if (alertIndicator != null && viewCamera != null)
        alertIndicator.transform.rotation = viewCamera.rotation;
}
private void ShowAlert(bool visible)
{
    // Remember the alert state even when the icon's animation blinks it off.
    isAlerted = visible;
    if (alertIndicator != null)
        alertIndicator.SetActive(visible);

    SetAlertSound(visible && !IsStunned && isActiveAndEnabled);
}

private void SetAlertSound(bool active)
{
    alertSoundUsers.Remove(this);
    if (alertSoundSource == null)
        return;

    if (active)
        alertSoundUsers.Add(this);

    // A guard calming down must not silence another guard sharing this source.
    bool shouldPlay = false;
    foreach (EnemyPatrol guard in alertSoundUsers)
    {
        if (guard != null && guard.alertSoundSource == alertSoundSource)
        {
            shouldPlay = true;
            break;
        }
    }

    GameObject soundObject = alertSoundSource.gameObject;
    if (shouldPlay)
    {
        if (!soundObject.activeSelf)
            soundObject.SetActive(true);
        if (!alertSoundSource.isPlaying)
            alertSoundSource.Play();
    }
    else
    {
        alertSoundSource.Stop();
        if (soundObject.activeSelf)
            soundObject.SetActive(false);
    }
}

    private IEnumerator Start()
    {
        var agent = GetComponent<NavMeshAgent>();

        if (pointA == null || pointB == null || player == null || !agent.isOnNavMesh)
        {
            Debug.LogWarning("Assign the player and both points, and place the enemy on the NavMesh.", this);
            yield break;
        }

        var checkInterval = new WaitForSeconds(0.15f);
        Transform nextPoint = pointA;
        bool chasing = false;

        agent.speed = patrolSpeed;
        RestoreAgentStop();
        agent.SetDestination(nextPoint.position);

        while (agent.isOnNavMesh)
        {
            yield return checkInterval;

            if (IsStunned)
                continue;

            RestoreAgentStop();

            float distance = Vector3.Distance(transform.position, player.position);

            if (chasing && (distance > GiveUpRange || !HasLineOfSightToPlayer()))
            {
                chasing = false;
                ShowAlert(false);
                agent.speed = patrolSpeed;
                agent.ResetPath();
                agent.SetDestination(nextPoint.position);
                continue;
            }

            if (!chasing && distance <= sightDistance && CanSeePlayer())
            {
                chasing = true;
                  ShowAlert(true);
                agent.speed = chaseSpeed;
            }

            if (chasing)
            {
                agent.SetDestination(player.position);
            }
            else if (!agent.pathPending &&
                     agent.remainingDistance <= agent.stoppingDistance + 0.05f)
            {
                nextPoint = nextPoint == pointA ? pointB : pointA;
                agent.SetDestination(nextPoint.position);
            }
        }
    }

    private bool CanSeePlayer()
    {
        Vector3 direction = player.position - transform.position;
        direction.y = 0f;

        // 45 degrees on either side gives the guard a 90-degree view.
        if (Vector3.Angle(transform.forward, direction) > 45f)
            return false;

        return HasLineOfSightToPlayer();
    }

    private bool HasLineOfSightToPlayer()
    {
        if (player == null)
            return false;

        Vector3 eyes = transform.position + Vector3.up * 1.25f;
        Vector3 chest = player.position + Vector3.up * 0.8f;

        if (!Physics.Linecast(eyes, chest, out RaycastHit hit,
                              sightMask, QueryTriggerInteraction.Ignore))
            return true;

        return hit.transform == player || hit.transform.IsChildOf(player);
    }
}
