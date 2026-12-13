using UnityEngine;
using TMPro;

public class TokenCount : MonoBehaviour
{
    public static TokenCount Tom { get; private set; }

    [SerializeField] private TextMeshProUGUI textbox;
    [SerializeField] private int totalTokens;

    void Awake()
    {
        if (Tom != null && Tom != this)
        {
            Destroy(gameObject);
            return;
        }

        Tom = this;
    }

    void Start()
    {
        UpdateTextbox();
    }

    void OnDestroy()
    {
        if (Tom == this) Tom = null;
    }

    public void AddTokens(int amount)
    {
        totalTokens += amount;
        UpdateTextbox();
    }

    public void RemoveTokens(int amount)
    {
        totalTokens = Mathf.Max(0, totalTokens - amount);
        UpdateTextbox();
    }

    private void UpdateTextbox()
    {
        textbox.text = $"Token: {totalTokens:D4}";
    }
}