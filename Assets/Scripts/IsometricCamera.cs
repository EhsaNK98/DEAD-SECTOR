using UnityEngine;

namespace DeadSector
{
    public sealed class IsometricCamera : MonoBehaviour
    {
        private GameRuntime runtime;
        private Camera cameraComponent;
        private float rotationStep;
        private float targetZoom = 11f;
        private Vector2 previousPinch;

        public void Initialize(GameRuntime owner)
        {
            runtime = owner;
            cameraComponent = GetComponent<Camera>();
            if (cameraComponent == null)
                cameraComponent = gameObject.AddComponent<Camera>();
            cameraComponent.orthographic = true;
            cameraComponent.orthographicSize = targetZoom;
            cameraComponent.nearClipPlane = 0.1f;
            cameraComponent.farClipPlane = 180f;
            cameraComponent.tag = "MainCamera";
            if (GetComponent<AudioListener>() == null)
                gameObject.AddComponent<AudioListener>();
            SnapToTarget();
        }

        private void Update()
        {
            if (Input.touchCount == 2)
            {
                Touch first = Input.GetTouch(0);
                Touch second = Input.GetTouch(1);
                Vector2 currentPinch = first.position - second.position;
                if (previousPinch.sqrMagnitude > 0f && currentPinch.sqrMagnitude > 0f)
                {
                    float ratio = currentPinch.magnitude / previousPinch.magnitude;
                    targetZoom = Mathf.Clamp(targetZoom / ratio, 6f, 18f);
                }
                previousPinch = currentPinch;
            }
            else
            {
                previousPinch = Vector2.zero;
            }
            if (Input.GetKeyDown(KeyCode.C))
                Rotate();
        }

        private void LateUpdate()
        {
            if (runtime == null || cameraComponent == null)
                return;
            Vector3 target = runtime.Mode == GameMode.Raid && runtime.Player != null
                ? runtime.Player.transform.position
                : new Vector3(0f, 0f, 0f);
            target.y = 0f;
            Quaternion rotation = Quaternion.Euler(0f, rotationStep, 0f);
            Vector3 offset = rotation * new Vector3(12f, 18f, 12f);
            Vector3 desiredPosition = target + offset;
            transform.position = Vector3.Lerp(transform.position, desiredPosition, 1f - Mathf.Exp(-8f * Time.deltaTime));
            Quaternion desiredRotation = Quaternion.LookRotation(target - desiredPosition, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, 1f - Mathf.Exp(-10f * Time.deltaTime));
            cameraComponent.orthographicSize = Mathf.Lerp(cameraComponent.orthographicSize, targetZoom, 1f - Mathf.Exp(-8f * Time.deltaTime));
        }

        private void SnapToTarget()
        {
            Vector3 target = runtime != null && runtime.Mode == GameMode.Raid && runtime.Player != null
                ? runtime.Player.transform.position
                : Vector3.zero;
            target.y = 0f;
            Quaternion rotation = Quaternion.Euler(0f, rotationStep, 0f);
            transform.position = target + rotation * new Vector3(12f, 18f, 12f);
            transform.rotation = Quaternion.LookRotation(target - transform.position, Vector3.up);
        }

        public void Rotate()
        {
            rotationStep += 90f;
        }
    }
}
