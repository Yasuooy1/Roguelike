using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class RoomTransitionIntro : MonoBehaviour
{
    public static RoomTransitionIntro instance;

    [Header("Fade Settings")]
    public float fadeOutTime = 0.35f;
    public float fadeInTime = 0.45f;
    public Color fadeColor = Color.black;
    public AudioClip transitionSfx;

    [Header("Minimal Stage Title (ชื่อด่านฟอนต์พิกเซลแบบไม่มีกรอบ)")]
    public bool showStageBanner = true;
    public TMP_FontAsset pixelFont;
    public float bannerHoldTime = 1.5f;

    private Canvas _canvas;
    private Image _fadeImage;
    private CanvasGroup _bannerGroup;
    private TextMeshProUGUI _titleText;
    private TextMeshProUGUI _subtitleText;
    private bool _isPlaying;

    public bool IsPlaying => _isPlaying;

    void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (instance != this)
        {
            Destroy(gameObject);
            return;
        }

        BuildFadeCanvas();
    }

    public void PlayIntro(string stageTitle, string subtitle, Action onMidpoint = null, Action onComplete = null)
    {
        if (_isPlaying) return;
        StartCoroutine(FadeTransitionRoutine(stageTitle, subtitle, null, onMidpoint, onComplete));
    }

    public void PlaySceneTransition(string sceneName, string stageTitle, string subtitle, Action onComplete = null)
    {
        if (_isPlaying) return;
        StartCoroutine(FadeTransitionRoutine(stageTitle, subtitle, sceneName, null, onComplete));
    }

    private IEnumerator FadeTransitionRoutine(string stageTitle, string subtitle, string sceneToLoad, Action onMidpoint, Action onComplete)
    {
        _isPlaying = true;
        _canvas.gameObject.SetActive(true);

        if (transitionSfx != null)
        {
            SFX2D.Play(transitionSfx, 0.8f);
        }

        // 1. Fade to black
        yield return StartCoroutine(FadeAlpha(0f, 1f, fadeOutTime));

        // 2. Load next scene or run midpoint callback
        if (!string.IsNullOrEmpty(sceneToLoad))
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneToLoad);
            while (op != null && !op.isDone) yield return null;
            yield return null;
        }
        else
        {
            onMidpoint?.Invoke();
            yield return null;
        }

        // 3. Fade back into the new scene
        yield return StartCoroutine(FadeAlpha(1f, 0f, fadeInTime));

        // 4. Minimal frameless pixel-font stage title floating cleanly over the new scene
        if (showStageBanner && !string.IsNullOrEmpty(stageTitle) && _titleText != null)
        {
            if (pixelFont == null) pixelFont = FindScenePixelFont();
            if (pixelFont != null)
            {
                _titleText.font = pixelFont;
                if (_subtitleText != null) _subtitleText.font = pixelFont;
            }

            _titleText.text = stageTitle;
            if (_subtitleText != null) _subtitleText.text = subtitle ?? "";
            _bannerGroup.gameObject.SetActive(true);

            yield return StartCoroutine(FadeBanner(0f, 1f, 0.3f));
            yield return new WaitForSecondsRealtime(bannerHoldTime);
            yield return StartCoroutine(FadeBanner(1f, 0f, 0.4f));

            _bannerGroup.gameObject.SetActive(false);
        }

        _canvas.gameObject.SetActive(false);
        _isPlaying = false;
        onComplete?.Invoke();
    }

    private IEnumerator FadeAlpha(float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            Color c = fadeColor;
            c.a = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
            _fadeImage.color = c;
            yield return null;
        }
        Color end = fadeColor;
        end.a = to;
        _fadeImage.color = end;
    }

    private IEnumerator FadeBanner(float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            _bannerGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
            yield return null;
        }
        _bannerGroup.alpha = to;
    }

    private void BuildFadeCanvas()
    {
        GameObject canvasObj = new GameObject("SceneFadeCanvas");
        canvasObj.transform.SetParent(transform, false);

        _canvas = canvasObj.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 999;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject fadeObj = new GameObject("FadeImage");
        fadeObj.transform.SetParent(canvasObj.transform, false);
        _fadeImage = fadeObj.AddComponent<Image>();
        _fadeImage.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, 0f);
        _fadeImage.raycastTarget = false;
        RectTransform rt = _fadeImage.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        GameObject bannerObj = new GameObject("StageTitleBanner");
        bannerObj.transform.SetParent(canvasObj.transform, false);
        _bannerGroup = bannerObj.AddComponent<CanvasGroup>();
        _bannerGroup.alpha = 0f;

        RectTransform bannerRt = bannerObj.AddComponent<RectTransform>();
        bannerRt.anchorMin = new Vector2(0.5f, 1f);
        bannerRt.anchorMax = new Vector2(0.5f, 1f);
        bannerRt.pivot = new Vector2(0.5f, 1f);
        bannerRt.anchoredPosition = new Vector2(0f, -95f);
        bannerRt.sizeDelta = new Vector2(900f, 120f);

        GameObject titleObj = new GameObject("TitleText");
        titleObj.transform.SetParent(bannerObj.transform, false);
        _titleText = titleObj.AddComponent<TextMeshProUGUI>();
        if (pixelFont != null) _titleText.font = pixelFont;
        _titleText.fontSize = 46f;
        _titleText.alignment = TextAlignmentOptions.Bottom;
        _titleText.color = Color.white;
        _titleText.outlineWidth = 0.28f;
        _titleText.outlineColor = Color.black;
        _titleText.raycastTarget = false;
        RectTransform titleRt = _titleText.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 0.48f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.offsetMin = Vector2.zero;
        titleRt.offsetMax = Vector2.zero;

        GameObject subObj = new GameObject("SubtitleText");
        subObj.transform.SetParent(bannerObj.transform, false);
        _subtitleText = subObj.AddComponent<TextMeshProUGUI>();
        if (pixelFont != null) _subtitleText.font = pixelFont;
        _subtitleText.fontSize = 24f;
        _subtitleText.alignment = TextAlignmentOptions.Top;
        _subtitleText.color = new Color(0.88f, 0.92f, 1f, 0.95f);
        _subtitleText.outlineWidth = 0.24f;
        _subtitleText.outlineColor = Color.black;
        _subtitleText.raycastTarget = false;
        RectTransform subRt = _subtitleText.rectTransform;
        subRt.anchorMin = new Vector2(0f, 0f);
        subRt.anchorMax = new Vector2(1f, 0.45f);
        subRt.offsetMin = Vector2.zero;
        subRt.offsetMax = Vector2.zero;

        bannerObj.SetActive(false);
        _canvas.gameObject.SetActive(false);
    }

    private TMP_FontAsset FindScenePixelFont()
    {
        TextMeshProUGUI[] allTexts = FindObjectsOfType<TextMeshProUGUI>(true);
        foreach (TextMeshProUGUI tmp in allTexts)
        {
            if (tmp != null && tmp != _titleText && tmp != _subtitleText && tmp.font != null && !tmp.font.name.Contains("LiberationSans"))
            {
                return tmp.font;
            }
        }
        return null;
    }
}
