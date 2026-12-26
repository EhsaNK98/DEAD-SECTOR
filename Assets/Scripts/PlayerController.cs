using System.Collections.Generic;
using UnityEngine;

namespace DeadSector
{
    public sealed class PlayerController : MonoBehaviour
    {
        public GameRuntime runtime;
        public float Health { get; private set; }
        public float Stamina { get; private set; }
        public bool IsAlive { get { return Health > 0f; } }
        public WeaponDefinition CurrentWeapon { get; private set; }
        public int Magazine { get; private set; }
        public bool IsReloading { get; private set; }
        public float ReloadProgress { get; private set; }

        private CharacterController controller;
        private GameObject model;
        private readonly Dictionary<string, int> magazines = new Dictionary<string, int>();
        private float fireCooldown;
        private float reloadTimer;
        private float reloadTotal;
        private int pendingReload;
        private float verticalVelocity = -2f;
        private System.Random random = new System.Random();

        public void Initialize(GameRuntime owner)
        {
            runtime = owner;
            Health = 100f;
            Stamina = 100f;
            controller = gameObject.AddComponent<CharacterController>();
            controller.radius = 0.42f;
            controller.height = 1.85f;
            controller.center = new Vector3(0f, 0.925f, 0f);
            controller.stepOffset = 0.35f;
            CreateModel();
            SetLayerRecursively(GameLayers.Player);
            CurrentWeapon = GameContent.GetWeapon("m9_sidearm");
            Magazine = CurrentWeapon != null ? CurrentWeapon.magazineSize : 0;
            magazines[CurrentWeapon.id] = Magazine;
        }

        private void CreateModel()
        {
            model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            model.name = "Survivor";
            model.transform.SetParent(transform, false);
            model.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            model.transform.localScale = new Vector3(0.72f, 1.25f, 0.72f);
            Collider modelCollider = model.GetComponent<Collider>();
            if (modelCollider != null)
                Destroy(modelCollider);
            Renderer bodyRenderer = model.GetComponent<Renderer>();
            Material bodyMaterial = runtime.World != null ? runtime.World.GetMaterial(new Color(0.24f, 0.38f, 0.36f)) : null;
            if (bodyRenderer != null && bodyMaterial != null)
                bodyRenderer.sharedMaterial = bodyMaterial;

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Survivor Head";
            head.transform.SetParent(transform, false);
            head.transform.localPosition = new Vector3(0f, 1.72f, 0.04f);
            head.transform.localScale = Vector3.one * 0.4f;
            Collider headCollider = head.GetComponent<Collider>();
            if (headCollider != null)
                Destroy(headCollider);
            Renderer headRenderer = head.GetComponent<Renderer>();
            Material headMaterial = runtime.World != null ? runtime.World.GetMaterial(new Color(0.48f, 0.36f, 0.27f)) : null;
            if (headRenderer != null && headMaterial != null)
                headRenderer.sharedMaterial = headMaterial;

            GameObject weapon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            weapon.name = "Equipped Weapon";
            weapon.transform.SetParent(transform, false);
            weapon.transform.localPosition = new Vector3(0.43f, 1.05f, 0.48f);
            weapon.transform.localScale = new Vector3(0.16f, 0.18f, 0.85f);
            Collider weaponCollider = weapon.GetComponent<Collider>();
            if (weaponCollider != null)
                Destroy(weaponCollider);
            Renderer weaponRenderer = weapon.GetComponent<Renderer>();
            Material weaponMaterial = runtime.World != null ? runtime.World.GetMaterial(new Color(0.12f, 0.14f, 0.15f)) : null;
            if (weaponRenderer != null && weaponMaterial != null)
                weaponRenderer.sharedMaterial = weaponMaterial;
        }

        public void ResetForRaid(RaidSave savedRaid)
        {
            gameObject.SetActive(true);
            Health = savedRaid != null ? Mathf.Clamp(savedRaid.playerHealth, 1f, 100f) : 100f;
            Stamina = 100f;
            IsReloading = false;
            ReloadProgress = 0f;
            fireCooldown = 0f;
            verticalVelocity = -2f;
            string weaponId = savedRaid != null && !string.IsNullOrEmpty(savedRaid.weaponId) ? savedRaid.weaponId : "m9_sidearm";
            CurrentWeapon = GameContent.GetWeapon(weaponId) ?? GameContent.GetWeapon("m9_sidearm");
            Magazine = savedRaid != null ? savedRaid.magazine : CurrentWeapon.magazineSize;
            Magazine = Mathf.Clamp(Magazine, 0, CurrentWeapon.magazineSize);
            magazines[CurrentWeapon.id] = Magazine;
            Vector3 position = savedRaid != null
                ? new Vector3(savedRaid.playerX, 0f, savedRaid.playerZ)
                : new Vector3(0f, 0f, 0f);
            if (controller != null)
                controller.enabled = false;
            transform.position = position;
            transform.rotation = Quaternion.identity;
            if (controller != null)
                controller.enabled = true;
        }

        private void Update()
        {
            if (runtime == null || runtime.Mode != GameMode.Raid || !runtime.GameplayReady || !IsAlive)
                return;
            float delta = Time.deltaTime;
            fireCooldown = Mathf.Max(0f, fireCooldown - delta);
            UpdateReload(delta);
            HandleKeyboardActions();

            Vector2 input = runtime.UI != null ? runtime.UI.MoveInput : Vector2.zero;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) input.x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) input.x += 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) input.y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) input.y -= 1f;
            input = Vector2.ClampMagnitude(input, 1f);
            bool sprinting = (Input.GetKey(KeyCode.LeftShift) || input.magnitude > 0.92f) && Stamina > 2f && input.sqrMagnitude > 0.05f;
            float speed = sprinting ? 6.2f : 3.8f;
            if (sprinting)
                Stamina = Mathf.Max(0f, Stamina - 22f * delta);
            else
                Stamina = Mathf.Min(100f, Stamina + 14f * delta);

            Camera camera = Camera.main;
            Vector3 forward = camera != null ? Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 right = camera != null ? Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized : Vector3.right;
            Vector3 movement = right * input.x + forward * input.y;
            if (movement.sqrMagnitude > 0.01f)
            {
                movement.Normalize();
                if (controller != null)
                {
                    if (controller.isGrounded)
                        verticalVelocity = -2f;
                    else
                        verticalVelocity += Physics.gravity.y * delta;
                    controller.Move((movement * speed + Vector3.up * verticalVelocity) * delta);
                }
                else
                {
                    transform.position += movement * speed * delta;
                }
                if (!(runtime.UI != null && runtime.UI.IsAiming))
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(movement, Vector3.up), 1f - Mathf.Exp(-12f * delta));
            }
            else if (controller != null)
            {
                verticalVelocity += Physics.gravity.y * delta;
                controller.Move(Vector3.up * verticalVelocity * delta);
            }

            if ((runtime.UI != null && runtime.UI.FireHeld) || Input.GetKey(KeyCode.Space))
                TryFire();
        }

        private void HandleKeyboardActions()
        {
            if (Input.GetKeyDown(KeyCode.R))
                Reload();
            if (Input.GetKeyDown(KeyCode.Q))
                SwitchWeapon(1);
            if (Input.GetKeyDown(KeyCode.E))
                runtime.Interact();
            if (Input.GetKeyDown(KeyCode.I) && runtime.UI != null)
                runtime.UI.ToggleInventory();
            if (Input.GetKeyDown(KeyCode.Escape))
                runtime.TogglePause();
        }

        public void TryFire()
        {
            if (runtime == null || runtime.Mode != GameMode.Raid || !runtime.GameplayReady ||
                runtime.Enemies == null || !IsAlive || fireCooldown > 0f || IsReloading || CurrentWeapon == null)
                return;
            fireCooldown = CurrentWeapon.fireInterval;
            Vector3 origin = transform.position + Vector3.up * 1.1f;
            Vector3 direction = GetAimDirection(origin);
            if (direction.sqrMagnitude < 0.01f)
                direction = transform.forward;
            direction.Normalize();

            if (CurrentWeapon.category == "Melee")
            {
                FirePellets(origin, direction, 1);
                if (runtime.Audio != null)
                    runtime.Audio.PlayMelee();
                return;
            }
            if (Magazine <= 0)
            {
                Reload();
                return;
            }
            Magazine--;
            magazines[CurrentWeapon.id] = Magazine;
            FirePellets(origin, direction, CurrentWeapon.pellets);
            if (runtime.Audio != null)
                runtime.Audio.PlayWeapon(CurrentWeapon);
            runtime.NoiseLevel = 1f;
            runtime.Enemies.Alert(transform.position, CurrentWeapon.category == "Sniper rifle" ? 30f : 18f);
        }

        private float RandomRange(float minimum, float maximum)
        {
            return minimum + (float)random.NextDouble() * (maximum - minimum);
        }

        private void FirePellets(Vector3 origin, Vector3 direction, int pelletCount)
        {
            if (runtime == null || runtime.Enemies == null)
                return;
            for (int i = 0; i < pelletCount; i++)
            {
                float spread = CurrentWeapon.spreadDegrees;
                Vector3 shotDirection = Quaternion.AngleAxis(RandomRange(-spread, spread), Vector3.up) * direction;
                shotDirection = Quaternion.AngleAxis(RandomRange(-spread * 0.35f, spread * 0.35f), Vector3.right) * shotDirection;
                EnemyAI target;
                Vector3 hitPoint;
                runtime.Enemies.RaycastShot(origin, shotDirection, CurrentWeapon.range, true, out target, out hitPoint);
                if (target != null)
                    target.TakeDamage(CurrentWeapon.damage);
                SpawnTracer(origin, hitPoint);
            }
        }

        private Vector3 GetAimDirection(Vector3 origin)
        {
            if (runtime.UI != null)
            {
                Vector3 uiDirection = runtime.UI.GetAimDirection(origin);
                if (uiDirection.sqrMagnitude > 0.01f)
                    return uiDirection.normalized;
            }
            EnemyAI nearest = runtime.Enemies != null ? runtime.Enemies.FindNearest(transform.position, CurrentWeapon.range) : null;
            if (nearest != null)
                return (nearest.transform.position + Vector3.up - origin).normalized;
            return transform.forward;
        }

        private void SpawnTracer(Vector3 origin, Vector3 end)
        {
            if (runtime.World == null)
                return;
            GameObject tracer = new GameObject("Shot Tracer");
            LineRenderer line = tracer.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.SetPosition(0, origin);
            line.SetPosition(1, end);
            line.startWidth = 0.025f;
            line.endWidth = 0.008f;
            line.material = runtime.World.GetMaterial(new Color(1.0f, 0.72f, 0.25f), true);
            Destroy(tracer, 0.07f);
        }

        public void Reload()
        {
            if (CurrentWeapon == null || CurrentWeapon.category == "Melee" || IsReloading || CurrentWeapon.reloadTime <= 0f)
                return;
            int needed = CurrentWeapon.magazineSize - Magazine;
            if (needed <= 0)
                return;
            if (runtime.GetAmmo(CurrentWeapon.ammoType) <= 0)
            {
                if (runtime.UI != null)
                    runtime.UI.ShowNotification("No reserve ammunition for " + CurrentWeapon.displayName + ".");
                return;
            }
            IsReloading = true;
            reloadTotal = CurrentWeapon.reloadTime;
            reloadTimer = reloadTotal;
            pendingReload = needed;
            ReloadProgress = 0f;
            if (runtime.Audio != null)
                runtime.Audio.PlayReload();
        }

        private void UpdateReload(float delta)
        {
            if (!IsReloading)
                return;
            reloadTimer -= delta;
            ReloadProgress = 1f - Mathf.Clamp01(reloadTimer / Mathf.Max(0.01f, reloadTotal));
            if (reloadTimer > 0f)
                return;
            int loaded = runtime.ConsumeAmmo(CurrentWeapon.ammoType, pendingReload);
            Magazine += loaded;
            magazines[CurrentWeapon.id] = Magazine;
            IsReloading = false;
            ReloadProgress = 0f;
            if (loaded == 0 && runtime.UI != null)
                runtime.UI.ShowNotification("The reserve ammunition was no longer available.");
            runtime.Save();
        }

        public void SwitchWeapon(int direction)
        {
            if (runtime == null || CurrentWeapon == null)
                return;
            List<string> ids = runtime.GetUnlockedWeaponIds();
            if (ids.Count <= 1)
                return;
            magazines[CurrentWeapon.id] = Magazine;
            int index = ids.IndexOf(CurrentWeapon.id);
            if (index < 0)
                index = 0;
            index = (index + direction + ids.Count) % ids.Count;
            CurrentWeapon = GameContent.GetWeapon(ids[index]);
            IsReloading = false;
            ReloadProgress = 0f;
            Magazine = magazines.ContainsKey(CurrentWeapon.id) ? magazines[CurrentWeapon.id] : 0;
            if (CurrentWeapon.category == "Melee")
                Magazine = 1;
            if (runtime.UI != null)
                runtime.UI.ShowNotification("Equipped " + CurrentWeapon.displayName + ".");
        }

        public void TakeDamage(float amount)
        {
            if (runtime == null || !IsAlive || runtime.Mode != GameMode.Raid || amount <= 0f)
                return;
            Health = Mathf.Max(0f, Health - amount);
            if (runtime.UI != null)
                runtime.UI.DamageFlash();
            if (Health <= 0f)
                runtime.OnPlayerDied();
        }

        public void Heal(float amount)
        {
            Health = Mathf.Clamp(Health + amount, 0f, 100f);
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
