using UnityEngine;

namespace DeadSector
{
    public enum EnemyKind
    {
        Walker,
        Runner,
        Brute,
        Screamer
    }

    public enum AIState
    {
        Patrol,
        Investigate,
        Chase,
        Attack,
        Search,
        Dead
    }

    public sealed class EnemyAI : MonoBehaviour
    {
        public EnemyKind kind;
        public AIState state = AIState.Patrol;
        public float health = 60f;
        public GameRuntime runtime;

        private CharacterController controller;
        private Vector3 spawnPosition;
        private Vector3 patrolTarget;
        private Vector3 lastKnownPlayerPosition;
        private float maxHealth = 60f;
        private float speed = 2.2f;
        private float detectionRange = 10f;
        private float hearingRange = 15f;
        private float attackRange = 1.65f;
        private float attackDamage = 8f;
        private float attackCooldown;
        private float stateTimer;
        private float senseTimer;
        private float lostSightTimer;
        private float verticalVelocity = -2f;
        private float hitFlash;
        private Renderer bodyRenderer;
        private Color baseColor;

        public void Initialize(GameRuntime owner, EnemyKind enemyKind, Vector3 spawn)
        {
            runtime = owner;
            kind = enemyKind;
            spawnPosition = spawn;
            ConfigureStats();
            CreateModel();
            controller = gameObject.AddComponent<CharacterController>();
            controller.radius = kind == EnemyKind.Brute ? 0.58f : 0.42f;
            controller.height = kind == EnemyKind.Brute ? 2.25f : 1.85f;
            controller.center = new Vector3(0f, controller.height * 0.5f, 0f);
            controller.stepOffset = 0.35f;
            // The visual primitive colliders are intentionally removed. Keep a simple
            // trigger hitbox on the root so shots and line-of-sight queries have a target.
            BoxCollider hitbox = gameObject.AddComponent<BoxCollider>();
            hitbox.isTrigger = true;
            hitbox.center = controller.center;
            hitbox.size = new Vector3(controller.radius * 2f, controller.height, controller.radius * 2f);
            SetLayerRecursively(GameLayers.Infected);
            ResetForRaid();
        }

        private void ConfigureStats()
        {
            switch (kind)
            {
                case EnemyKind.Runner:
                    maxHealth = 38f;
                    speed = 4.1f;
                    detectionRange = 13f;
                    hearingRange = 22f;
                    attackDamage = 6f;
                    baseColor = new Color(0.42f, 0.30f, 0.22f);
                    break;
                case EnemyKind.Brute:
                    maxHealth = 145f;
                    speed = 1.45f;
                    detectionRange = 9f;
                    hearingRange = 12f;
                    attackRange = 2.0f;
                    attackDamage = 18f;
                    baseColor = new Color(0.30f, 0.24f, 0.25f);
                    break;
                case EnemyKind.Screamer:
                    maxHealth = 55f;
                    speed = 2.7f;
                    detectionRange = 16f;
                    hearingRange = 28f;
                    attackDamage = 7f;
                    baseColor = new Color(0.42f, 0.20f, 0.30f);
                    break;
                default:
                    maxHealth = 65f;
                    speed = 2.1f;
                    detectionRange = 10f;
                    hearingRange = 16f;
                    attackDamage = 9f;
                    baseColor = new Color(0.30f, 0.38f, 0.27f);
                    break;
            }
            health = maxHealth;
        }

        private void CreateModel()
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Infected Body";
            body.transform.SetParent(transform, false);
            body.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            body.transform.localScale = kind == EnemyKind.Brute ? new Vector3(1.05f, 1.45f, 1.05f) : new Vector3(0.72f, 1.25f, 0.72f);
            Collider bodyCollider = body.GetComponent<Collider>();
            if (bodyCollider != null)
                Destroy(bodyCollider);
            bodyRenderer = body.GetComponent<Renderer>();
            Material bodyMaterial = runtime != null && runtime.World != null ? runtime.World.GetMaterial(baseColor) : null;
            if (bodyRenderer != null && bodyMaterial != null)
                bodyRenderer.sharedMaterial = bodyMaterial;

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Infected Head";
            head.transform.SetParent(transform, false);
            head.transform.localPosition = new Vector3(0f, 1.75f, 0.08f);
            head.transform.localScale = Vector3.one * (kind == EnemyKind.Brute ? 0.58f : 0.42f);
            Collider headCollider = head.GetComponent<Collider>();
            if (headCollider != null)
                Destroy(headCollider);
            Renderer headRenderer = head.GetComponent<Renderer>();
            Material headMaterial = runtime != null && runtime.World != null ? runtime.World.GetMaterial(baseColor * 1.15f) : null;
            if (headRenderer != null && headMaterial != null)
                headRenderer.sharedMaterial = headMaterial;
        }

        public void ResetForRaid()
        {
            state = AIState.Patrol;
            health = maxHealth;
            attackCooldown = 0f;
            stateTimer = 0f;
            senseTimer = Random.Range(0f, 0.2f);
            lostSightTimer = 0f;
            verticalVelocity = -2f;
            patrolTarget = spawnPosition + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
            lastKnownPlayerPosition = spawnPosition;
            if (controller != null)
                controller.enabled = false;
            transform.position = spawnPosition;
            transform.rotation = Quaternion.identity;
            if (controller != null)
                controller.enabled = true;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            if (runtime == null || runtime.Mode != GameMode.Raid || runtime.Player == null || !runtime.Player.IsAlive)
                return;
            float delta = Time.deltaTime;
            attackCooldown = Mathf.Max(0f, attackCooldown - delta);
            stateTimer = Mathf.Max(0f, stateTimer - delta);
            hitFlash = Mathf.Max(0f, hitFlash - delta);
            if (bodyRenderer != null && bodyRenderer.sharedMaterial != null)
            {
                Color flashColor = hitFlash > 0f ? baseColor * 2.2f : baseColor;
                if (bodyRenderer.sharedMaterial.HasProperty("_BaseColor"))
                    bodyRenderer.sharedMaterial.SetColor("_BaseColor", flashColor);
                if (bodyRenderer.sharedMaterial.HasProperty("_Color"))
                    bodyRenderer.sharedMaterial.SetColor("_Color", flashColor);
            }

            Vector3 toPlayer = runtime.Player.transform.position - transform.position;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            senseTimer -= delta;
            if (senseTimer <= 0f)
            {
                senseTimer = 0.18f + Random.value * 0.08f;
                SensePlayer(distance);
            }

            if (state == AIState.Chase || state == AIState.Attack)
            {
                lastKnownPlayerPosition = runtime.Player.transform.position;
                if (distance <= attackRange)
                {
                    state = AIState.Attack;
                    if (attackCooldown <= 0f)
                    {
                        attackCooldown = kind == EnemyKind.Runner ? 0.75f : 1.15f;
                        runtime.Player.TakeDamage(attackDamage);
                        if (runtime.Audio != null)
                            runtime.Audio.PlayEnemy(kind);
                    }
                }
                else
                {
                    state = AIState.Chase;
                    MoveToward(runtime.Player.transform.position, delta);
                }
            }
            else if (state == AIState.Investigate || state == AIState.Search)
            {
                if (stateTimer <= 0f && state == AIState.Search)
                {
                    state = AIState.Patrol;
                    patrolTarget = spawnPosition;
                }
                else
                {
                    MoveToward(lastKnownPlayerPosition, delta);
                }
            }
            else if (state == AIState.Patrol)
            {
                if (Vector3.Distance(transform.position, patrolTarget) < 0.7f)
                    patrolTarget = spawnPosition + new Vector3(Random.Range(-5f, 5f), 0f, Random.Range(-5f, 5f));
                MoveToward(patrolTarget, delta);
            }
        }

        private void SensePlayer(float distance)
        {
            bool visible = distance <= detectionRange && HasLineOfSight();
            if (visible)
            {
                state = AIState.Chase;
                lostSightTimer = 0f;
                lastKnownPlayerPosition = runtime.Player.transform.position;
                return;
            }
            if (state == AIState.Chase || state == AIState.Attack)
            {
                lostSightTimer += 0.2f;
                if (lostSightTimer > 4f)
                {
                    state = AIState.Search;
                    stateTimer = 3.5f;
                }
            }
            else if (distance < detectionRange * 0.55f)
            {
                state = AIState.Investigate;
                stateTimer = 4f;
                lastKnownPlayerPosition = runtime.Player.transform.position;
            }
        }

        private bool HasLineOfSight()
        {
            Vector3 origin = transform.position + Vector3.up * 1.2f;
            Vector3 target = runtime.Player.transform.position + Vector3.up * 1.0f;
            Vector3 direction = target - origin;
            float distance = direction.magnitude;
            if (distance < 0.1f)
                return true;
            direction /= distance;
            RaycastHit hit;
            if (Physics.Raycast(origin, direction, out hit, distance, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                return hit.distance >= distance - 0.45f;
            return true;
        }

        private void MoveToward(Vector3 target, float delta)
        {
            Vector3 direction = target - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.04f)
                return;
            direction.Normalize();
            if (controller != null)
            {
                if (controller.isGrounded)
                    verticalVelocity = -2f;
                else
                    verticalVelocity += Physics.gravity.y * delta;
                controller.Move((direction * speed + Vector3.up * verticalVelocity) * delta);
            }
            else
            {
                transform.position += direction * speed * delta;
            }
            Quaternion desiredRotation = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, 1f - Mathf.Exp(-8f * delta));
        }

        public void HearNoise(Vector3 position, float radius)
        {
            if (state == AIState.Dead || Vector3.Distance(transform.position, position) > radius + hearingRange)
                return;
            if (state != AIState.Chase && state != AIState.Attack)
            {
                state = AIState.Investigate;
                stateTimer = 5f;
                lastKnownPlayerPosition = position;
            }
        }

        public void TakeDamage(float amount)
        {
            if (state == AIState.Dead || amount <= 0f)
                return;
            health -= amount;
            hitFlash = 0.12f;
            if (runtime != null && runtime.Player != null)
            {
                state = AIState.Chase;
                lastKnownPlayerPosition = runtime.Player.transform.position;
                lostSightTimer = 0f;
            }
            if (health <= 0f)
            {
                state = AIState.Dead;
                if (runtime != null)
                    runtime.OnEnemyKilled(this);
                gameObject.SetActive(false);
            }
        }

        private void SetLayerRecursively(int layer)
        {
            gameObject.layer = layer;
            foreach (Transform child in transform)
                SetChildLayer(child, layer);
        }

        private static void SetChildLayer(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            foreach (Transform child in root)
                SetChildLayer(child, layer);
        }
    }
}
