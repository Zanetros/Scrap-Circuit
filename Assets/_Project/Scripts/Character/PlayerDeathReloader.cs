using System.Collections;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ScrapCircuit.Character
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HealthComponent))]
    public sealed class PlayerDeathReloader : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float reloadDelay = 0f;

        private HealthComponent _health;
        private bool _reloading;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _health.Died += OnPlayerDied;
            }
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Died -= OnPlayerDied;
            }
        }

        private void OnPlayerDied()
        {
            if (_reloading)
            {
                return;
            }

            _reloading = true;
            if (reloadDelay <= 0f)
            {
                ReloadCurrentScene();
            }
            else
            {
                StartCoroutine(ReloadAfterDelay());
            }
        }

        private IEnumerator ReloadAfterDelay()
        {
            yield return new WaitForSeconds(reloadDelay);
            ReloadCurrentScene();
        }

        private static void ReloadCurrentScene()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.buildIndex >= 0)
            {
                SceneManager.LoadScene(activeScene.buildIndex);
            }
            else
            {
                SceneManager.LoadScene(activeScene.name);
            }
        }
    }
}
