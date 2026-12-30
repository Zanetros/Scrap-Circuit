using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ScrapCircuit.Core
{
    [DisallowMultipleComponent]
    public sealed class SceneTransitionFader : MonoBehaviour
    {
        private static SceneTransitionFader _instance;

        private float _alpha;
        private bool _isTransitioning;

        public static bool IsTransitioning => _instance != null && _instance._isTransitioning;

        public static void LoadSceneWithFade(
            string sceneName,
            float fadeOutDuration = 0.25f,
            float fadeInDuration = 0.35f)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                return;
            }

            SceneTransitionFader fader = EnsureInstance();
            if (fader._isTransitioning)
            {
                return;
            }

            fader.StartCoroutine(fader.TransitionRoutine(sceneName, fadeOutDuration, fadeInDuration));
        }

        private static SceneTransitionFader EnsureInstance()
        {
            if (_instance != null)
            {
                return _instance;
            }

            var obj = new GameObject("SceneTransitionFader");
            DontDestroyOnLoad(obj);
            _instance = obj.AddComponent<SceneTransitionFader>();
            return _instance;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private IEnumerator TransitionRoutine(string sceneName, float fadeOutDuration, float fadeInDuration)
        {
            _isTransitioning = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            PlayerControlGate.PushLock();

            yield return AnimateAlpha(0f, 1f, fadeOutDuration);

            AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName);
            while (loadOp != null && !loadOp.isDone)
            {
                yield return null;
            }

            PlayerControlGate.Reset();
            yield return AnimateAlpha(1f, 0f, fadeInDuration);

            _isTransitioning = false;
        }

        private IEnumerator AnimateAlpha(float from, float to, float duration)
        {
            float elapsed = 0f;
            float safeDuration = Mathf.Max(0.01f, duration);
            _alpha = from;

            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / safeDuration));
                _alpha = Mathf.Lerp(from, to, t);
                yield return null;
            }

            _alpha = to;
        }

        private void OnGUI()
        {
            if (_alpha <= 0.005f)
            {
                return;
            }

            Color prev = GUI.color;
            GUI.depth = -1000;
            GUI.color = new Color(0f, 0f, 0f, _alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }
}
