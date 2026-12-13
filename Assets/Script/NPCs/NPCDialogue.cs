using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class NPCDialogue : MonoBehaviour
{
    private static TMP_FontAsset pixelFont;
    public string[] dialogueLines;

    public GameObject dialogueBox;
    public TMP_Text dialogueText;
    public RectTransform panelRect;

    public Vector2 padding = new Vector2(40, 25);
    public float maxWidth = 500f;

    private int currentLine;
    private Transform dialogueCanvas;

    public static TMP_FontAsset PixelFont
    {
        get
        {
            if (pixelFont == null)
            {
                TextMeshProUGUI sceneText = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
                pixelFont = sceneText != null ? sceneText.font : TMP_Settings.defaultFontAsset;
            }
            return pixelFont;
        }
    }

    void Awake()
    {
        if (dialogueBox != null) dialogueBox.SetActive(false);
        TMP_FontAsset font = PixelFont;
        if (dialogueText != null) dialogueText.gameObject.SetActive(false);
        var root = new GameObject("Dialogue Bubble", typeof(RectTransform), typeof(Canvas));
        dialogueCanvas = root.transform;
        dialogueCanvas.SetParent(transform, false);
        dialogueCanvas.localPosition = Vector3.up * 1.6f;
        dialogueCanvas.localScale = Vector3.one * 0.008f;
        root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var background = root.AddComponent<UnityEngine.UI.Image>();
        background.color = new Color(0.04f, 0.04f, 0.04f, 0.95f);
        background.raycastTarget = false;
        dialogueBox = root;
        panelRect = root.GetComponent<RectTransform>();
        var label = new GameObject("Dialogue Text", typeof(RectTransform));
        label.transform.SetParent(panelRect, false);
        dialogueText = label.AddComponent<TextMeshProUGUI>();
        if (font != null) dialogueText.font = font;
        dialogueText.fontSize = 32;
        dialogueText.color = Color.white;
        dialogueText.alignment = TextAlignmentOptions.Center;
        dialogueText.raycastTarget = false;

        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);

        RectTransform textRect = dialogueText.rectTransform;
        textRect.SetParent(panelRect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = padding * 0.5f;
        textRect.offsetMax = -padding * 0.5f;
        dialogueText.enableWordWrapping = true;
        dialogueBox.SetActive(false);
    }

    void LateUpdate()
    {
        if (!dialogueBox.activeSelf || Camera.main == null) return;

        dialogueCanvas.rotation = Camera.main.transform.rotation;
    }

    public void StartDialogue()
    {
        CasinoHallProgression.Current?.PrepareNpcDialogue(gameObject, this);
        PokerRoomProgression.Current?.PrepareNpcDialogue(gameObject, this);

        if (dialogueLines == null || dialogueLines.Length == 0)
        {
            FindFirstObjectByType<PlayerDialogue>().EndDialogue();
            return;
        }

        currentLine = 0;
        dialogueBox.SetActive(true);
        ShowLine();
    }

    public void NextLine()
    {
        currentLine++;

        if (currentLine >= dialogueLines.Length)
        {
            dialogueBox.SetActive(false);
            FindFirstObjectByType<PlayerDialogue>().EndDialogue();
            CasinoHallProgression.Current?.DialogueFinished(gameObject);
            PokerRoomProgression.Current?.DialogueFinished(gameObject);
            return;
        }

        ShowLine();
    }

    public void Close()
    {
        if (dialogueBox != null) dialogueBox.SetActive(false);
    }

    void ShowLine()
    {
        dialogueText.text = dialogueLines[currentLine];

        dialogueText.ForceMeshUpdate();

        Vector2 textSize = dialogueText.GetPreferredValues(
            dialogueLines[currentLine],
            maxWidth,
            0
        );

        panelRect.sizeDelta = textSize + padding;
    }
}
