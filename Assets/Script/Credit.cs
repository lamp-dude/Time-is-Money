using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class Credit : MonoBehaviour
{
    [SerializeField] private Image text;
    [SerializeField] private Image background;

    [SerializeField] private float scrollSpeed = 80f;
    [SerializeField] private float fadeDuration = 5f;

    private bool playing;

    public void PlayCredits()
    {
        if (playing) return;

        playing = true;
        text.enabled = true;
        background.enabled = true;
        StartCoroutine(ScrollCredits());
    }

    private IEnumerator ScrollCredits()
    {
        RectTransform rect = text.rectTransform;
        RectTransform parent = rect.parent as RectTransform;

        float endY = parent.rect.yMax
                     + rect.rect.height * rect.pivot.y;

        while (rect.localPosition.y < endY)
        {
            rect.anchoredPosition += Vector2.up * scrollSpeed * Time.deltaTime;

            yield return null;
        }

        Color initialColor = background.color;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;

            background.color = Color.Lerp(
                initialColor,
                Color.black,
                Mathf.Clamp01(elapsed / fadeDuration)
            );

            yield return null;
        }

        background.color = Color.black;
        playing = false;
    }
}