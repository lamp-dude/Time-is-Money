using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class PokerRoomProgression : MonoBehaviour
{
    public static PokerRoomProgression Current { get; private set; }

    [SerializeField] private GameObject shufflerPuzzle;
    [SerializeField] private GameObject cabinetPuzzle;

    private enum Step { Guest, Shuffler, Cabinet, Dealer, Locker, Complete }
    private Step step;
    private Transform guest;
    private Transform otherGuest;
    private Transform lastGuest;
    private Transform cleverGuy;
    private Transform table;
    private Transform cabinet;
    private Transform dealer;
    private Transform locker;
    private GameObject puzzle;
    private PuzzleManager puzzleManager;
    private GameObject modal;
    private Camera mechanismCamera;
    private RenderTexture mechanismTexture;
    private Volume blurVolume;
    private UniversalAdditionalCameraData cameraData;
    private bool previousPostProcessing;
    private bool finishing;
    private bool guestResult;
    private bool dealerResult;
    private bool failedShuffler;
    private bool medallion;
    private bool nameTag;
    private string digits = "";
    private TextMeshProUGUI lockText;
    private Coroutine playerLine;
    private bool unlockedObjectiveShown;
    public bool IsPuzzleOpen => modal != null || playerLine != null;

    private void Awake()
    {
        if (Current != null && Current != this) { Destroy(this); return; }
        Current = this;
    }

    private void Start()
    {
        if (SceneManager.GetActiveScene().name != "CasinoHall") { enabled = false; return; }
        guest = Find("richguy_LOD0 (1)");
        otherGuest = Find("richguy_LOD0");
        table = Find("pokertable_LOD0 (8)");
        cabinet = Find("displaycabinet_LOD0");
        dealer = Find("headpokerdealer_LOD0");
        cleverGuy = Find("cleverguy_LOD0", "cleverguy");
        RegisterNpc(cleverGuy);
        RegisterNpc(guest);
        if (otherGuest != guest) RegisterNpc(otherGuest);
        RegisterNpc(dealer);
        AddTargetCollider(table);
        AddTargetCollider(cabinet);
        CreateLocker();
    }

    private bool HallUnlocked => CasinoHallProgression.Current != null && CasinoHallProgression.Current.PokerRoomUnlocked;

    private bool IsGuest(GameObject npc) => npc == guest?.gameObject || npc == otherGuest?.gameObject;

    public bool CanTalk(GameObject npc) => (!IsGuest(npc) && npc != dealer?.gameObject) || HallUnlocked;

    private static Transform Find(params string[] names)
    {
        foreach (string name in names)
            foreach (Transform item in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (item.name.Equals(name, StringComparison.OrdinalIgnoreCase)) return item;
        return null;
    }

    private static void RegisterNpc(Transform npc)
    {
        if (npc == null) return;
        if (npc.GetComponent<NPCDialogue>() == null) npc.gameObject.AddComponent<NPCDialogue>();
        if (npc.GetComponentInChildren<Collider>() == null)
        {
            var collider = npc.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 1f, 0f);
            collider.size = new Vector3(0.9f, 2f, 0.9f);
        }
    }

    private static void AddTargetCollider(Transform target)
    {
        if (target == null || target.GetComponentInChildren<Collider>() != null) return;
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
        var collider = target.gameObject.AddComponent<BoxCollider>();
        collider.center = target.InverseTransformPoint(bounds.center);
        collider.size = Vector3.Scale(bounds.size, new Vector3(1.05f, 1.05f, 1.05f));
    }

    private void CreateLocker()
    {
        locker = Find("dealerpodium_LOD0");
        AddTargetCollider(locker);
    }

    public bool TryGetWorldInteraction(Transform hit, out GameObject target)
    {
        target = null;
        if (!HallUnlocked || IsPuzzleOpen || hit == null) return false;
        Transform available = step switch
        {
            Step.Shuffler => table,
            Step.Cabinet => cabinet,
            Step.Locker => locker,
            _ => null
        };
        if (available == null || !(hit == available || hit.IsChildOf(available) || available.IsChildOf(hit))) return false;
        target = available.gameObject;
        return true;
    }

    public bool TryBeginWorldInteraction(GameObject target)
    {
        if (!HallUnlocked || target == null || IsPuzzleOpen) return false;
        if (step == Step.Shuffler && target == table?.gameObject) { OpenGearPuzzle(shufflerPuzzle); return true; }
        if (step == Step.Cabinet && target == cabinet?.gameObject)
        {
            if (medallion) { StartCoroutine(OpenCabinet()); return true; }
            return false;
        }
        if (step == Step.Locker && target == locker?.gameObject) { OpenLock(); return true; }
        return false;
    }

    public void PrepareNpcDialogue(GameObject npc, NPCDialogue dialogue)
    {
        if (!HallUnlocked) return;
        if (npc == cleverGuy?.gameObject)
        {
            dialogue.dialogueLines = new[]
            {
        "Did you know that flipping a coin ten times doesn't guarantee five heads?",
        "Probability has no memory.",
        "Why am I here?",
        "To gamble, I suppose.",
        "Humans are fascinating creatures."
    };
            return;
        }
        if (IsGuest(npc))
        {
            lastGuest = npc.transform;
            dialogue.dialogueLines = guestResult ? new[] { "...", "I was literally about to do that.", "Here. Take this stupid medallion. I don't even want it anymore." }
                : failedShuffler ? new[] { "Hmmmm... why don't you do that, and then do that?" }
                : step == Step.Guest ? new[] { "Don't interrupt me. I'm thinking.", "Actually, you look reasonably intelligent.", "I wanted to turn on the auto shuffler but it's broke.", "It took all the cards and I can't even play anymore." }
                : new[] { "The auto shuffler is still broken." };
        }
        else if (npc == dealer?.gameObject)
            dialogue.dialogueLines = dealerResult ? new[] { "Are you wearing gloves too?", "Do try not to touch anything expensive." }
                : step == Step.Dealer ? new[] { "Good evening. I'm afraid the boss is not accepting visitors.", "John! How can you forget your vest and shirt again!", "Come help set up today's exhibition! There is an extra set of uniforms in the locker under the dealer's podium." }
                : step == Step.Locker ? new[] { "The extra uniforms are in the locker under my podium." }
                : new[] { "Good evening. I'm afraid the boss is not accepting visitors." };
    }

    public void DialogueFinished(GameObject npc)
    {
        if (!HallUnlocked) return;
        if (IsGuest(npc))
        {
            if (guestResult) { guestResult = false; medallion = true; step = Step.Cabinet; SetObjective("Use the medallion on the display cabinet."); }
            else if (step == Step.Guest) { step = Step.Shuffler; SetObjective("Fix the auto shuffler at the poker table."); }
            else failedShuffler = false;
        }
        else if (npc == dealer?.gameObject)
        {
            if (dealerResult) { dealerResult = false; step = Step.Complete; SetObjective("Boss's lounge access granted."); }
            else if (step == Step.Dealer && nameTag) { step = Step.Locker; SetObjective("Open the locker beside the head dealer."); }
        }
    }

    private void OpenGearPuzzle(GameObject prefab)
    {
        if (prefab == null) { Debug.LogError("Poker room puzzle prefab is missing."); return; }
        puzzle = Instantiate(prefab);
        puzzle.transform.position = new Vector3(0f, -10000f, 0f);
        puzzle.transform.rotation = Quaternion.identity;
        SetLayer(puzzle.transform, LayerMask.NameToLayer("UI"));
        foreach (Canvas canvas in puzzle.GetComponentsInChildren<Canvas>(true))
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 1000;
            canvas.transform.localScale = Vector3.one;
        }
        CreateModal();
        CreateMechanismView();
        puzzleManager = puzzle.GetComponentInChildren<PuzzleManager>();
        if (puzzleManager != null) puzzleManager.Submitted += PuzzleSubmitted;
        FindFirstObjectByType<PlayerInteract>()?.SetInteractionMode(true);
    }

    private IEnumerator OpenCabinet()
    {
        yield return ShowPlayerLine("That medallion looks like it belongs here.");
        OpenGearPuzzle(cabinetPuzzle);
    }

    private void PuzzleSubmitted(PuzzleManager manager)
    {
        if (manager != puzzleManager || finishing) return;
        finishing = true;
        StartCoroutine(FinishGearPuzzle(manager.LastScore >= 40));
    }

    private IEnumerator FinishGearPuzzle(bool success)
    {
        yield return new WaitForSecondsRealtime(0.35f);
        Step completed = step;
        CloseModal();
        if (completed == Step.Shuffler)
        {
            if (success) { guestResult = true; SetObjective("Talk to the poker guest."); StartNpc(lastGuest != null ? lastGuest : guest); }
            else { failedShuffler = true; SetObjective("Try the auto shuffler again."); StartNpc(lastGuest != null ? lastGuest : guest); }
        }
        else if (completed == Step.Cabinet)
        {
            if (success) { nameTag = true; step = Step.Dealer; SetObjective("Show the name tag to the head dealer."); yield return ShowPlayerLine("Of course. Even their decorations have puzzles."); }
            else SetObjective("Try the display cabinet again.");
        }
    }

    private void StartNpc(Transform npc)
    {
        if (npc != null) FindFirstObjectByType<PlayerDialogue>()?.BeginDialogue(npc.GetComponent<NPCDialogue>());
    }

    private void OpenLock()
    {
        digits = "";
        CreateModal();
        GameObject panel = new GameObject("Combination Lock", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(modal.transform, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(600f, 320f);
        panel.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.09f, 0.98f);
        lockText = new GameObject("Lock Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        lockText.transform.SetParent(panel.transform, false);
        lockText.rectTransform.anchorMin = Vector2.zero;
        lockText.rectTransform.anchorMax = Vector2.one;
        lockText.rectTransform.offsetMin = new Vector2(24f, 20f);
        lockText.rectTransform.offsetMax = new Vector2(-24f, -20f);
        lockText.fontSize = 34f;
        lockText.alignment = TextAlignmentOptions.Center;
        RefreshLockText();
        FindFirstObjectByType<PlayerInteract>()?.SetInteractionMode(true);
    }

    private void RefreshLockText(string feedback = "")
    {
        if (lockText != null) lockText.text = "DEALER'S LOCKER\n" + digits.PadRight(3, '_') + "\nFour suits · Five cards · Two hole cards\nType three digits · Backspace to erase · Esc to close" + feedback;
    }

    private void Update()
    {
        if (!unlockedObjectiveShown && HallUnlocked)
        {
            unlockedObjectiveShown = true;
            SetObjective("Enter the poker room and talk to the guest at the poker table.");
        }
        if (modal == null || Keyboard.current == null || finishing) return;
        if (Keyboard.current.escapeKey.wasPressedThisFrame) { CloseModal(); return; }
        if (lockText == null) return;
        if (Keyboard.current.backspaceKey.wasPressedThisFrame && digits.Length > 0) digits = digits.Substring(0, digits.Length - 1);
        foreach (Key key in new[] { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 })
            if (Keyboard.current[key].wasPressedThisFrame && digits.Length < 3)
            {
                string keyName = key.ToString();
                digits += keyName[keyName.Length - 1];
            }
        if (digits.Length == 3)
        {
            if (digits == "452") { finishing = true; CloseModal(); dealerResult = true; SetObjective("Talk to the head dealer."); StartNpc(dealer); }
            else { digits = ""; RefreshLockText("\nWrong combination. Try again."); }
        }
        else RefreshLockText();
    }

    private IEnumerator ShowPlayerLine(string line)
    {
        playerLine = StartCoroutine(PlayerLineRoutine(line));
        yield return playerLine;
        playerLine = null;
    }

    private IEnumerator PlayerLineRoutine(string line)
    {
        GameObject root = new GameObject("Player Line", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1100;
        var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(root.transform, false);
        label.rectTransform.anchorMin = new Vector2(.15f, .08f);
        label.rectTransform.anchorMax = new Vector2(.85f, .22f);
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.fontSize = 32;
        label.alignment = TextAlignmentOptions.Center;
        label.text = line;
        FindFirstObjectByType<PlayerInteract>()?.SetInteractionMode(true);
        yield return new WaitForSecondsRealtime(1.5f);
        Destroy(root);
        FindFirstObjectByType<PlayerInteract>()?.SetInteractionMode(false);
    }

    private void CreateModal()
    {
        modal = new GameObject("Poker Puzzle Backdrop", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = modal.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 900;
        CanvasScaler scaler = modal.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        GameObject tint = new GameObject("Tint", typeof(RectTransform), typeof(Image));
        tint.transform.SetParent(modal.transform, false);
        RectTransform rect = tint.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        tint.GetComponent<Image>().color = new Color(.025f, .012f, .055f, .8f);
        tint.GetComponent<Image>().raycastTarget = false;
        Camera camera = Camera.main;
        if (camera == null) return;
        cameraData = camera.GetComponent<UniversalAdditionalCameraData>();
        if (cameraData != null) { previousPostProcessing = cameraData.renderPostProcessing; cameraData.renderPostProcessing = true; }
        blurVolume = new GameObject("Poker Puzzle Blur", typeof(Volume)).GetComponent<Volume>();
        blurVolume.isGlobal = true; blurVolume.priority = 100f; blurVolume.weight = 1f;
        blurVolume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        DepthOfField dof = blurVolume.profile.Add<DepthOfField>(true);
        dof.mode.Override(DepthOfFieldMode.Gaussian);
        dof.gaussianStart.Override(.1f); dof.gaussianEnd.Override(1.2f); dof.gaussianMaxRadius.Override(1f);
    }

    private void CreateMechanismView()
    {
        Renderer[] meshes = puzzle.GetComponentsInChildren<Renderer>();
        if (meshes.Length == 0) return;
        Bounds bounds = meshes[0].bounds;
        foreach (Renderer mesh in meshes) bounds.Encapsulate(mesh.bounds);
        mechanismTexture = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32);
        mechanismTexture.Create();
        mechanismCamera = new GameObject("Poker Mechanism Camera", typeof(Camera)).GetComponent<Camera>();
        mechanismCamera.orthographic = true;
        mechanismCamera.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.z) * 1.5f;
        mechanismCamera.transform.position = bounds.center + Vector3.up * (bounds.size.y + 100f);
        mechanismCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        mechanismCamera.nearClipPlane = .01f;
        mechanismCamera.farClipPlane = bounds.size.y + 200f;
        mechanismCamera.clearFlags = CameraClearFlags.SolidColor;
        mechanismCamera.backgroundColor = Color.clear;
        mechanismCamera.cullingMask = 1 << LayerMask.NameToLayer("UI");
        mechanismCamera.targetTexture = mechanismTexture;
        var view = new GameObject("Mechanism View", typeof(RectTransform), typeof(RawImage));
        view.transform.SetParent(modal.transform, false);
        RectTransform rect = view.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(650f, 650f);
        view.GetComponent<RawImage>().texture = mechanismTexture;
        view.GetComponent<RawImage>().raycastTarget = false;
    }

    private void CloseModal()
    {
        if (puzzleManager != null) puzzleManager.Submitted -= PuzzleSubmitted;
        puzzleManager = null;
        if (puzzle != null) { puzzle.SetActive(false); Destroy(puzzle); }
        puzzle = null;
        if (mechanismCamera != null) Destroy(mechanismCamera.gameObject);
        mechanismCamera = null;
        if (mechanismTexture != null) { mechanismTexture.Release(); Destroy(mechanismTexture); }
        mechanismTexture = null;
        if (modal != null) Destroy(modal);
        modal = null; lockText = null; digits = ""; finishing = false;
        if (blurVolume != null) { if (blurVolume.profile != null) Destroy(blurVolume.profile); Destroy(blurVolume.gameObject); }
        blurVolume = null;
        if (cameraData != null) cameraData.renderPostProcessing = previousPostProcessing;
        cameraData = null;
        FindFirstObjectByType<PlayerInteract>()?.SetInteractionMode(false);
    }

    private static void SetObjective(string objective) => CasinoHallProgression.Current?.SetPokerRoomObjective(objective);
    private static void SetLayer(Transform root, int layer)
    {
        root.gameObject.layer = layer;
        foreach (Transform child in root) SetLayer(child, layer);
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
        if (mechanismTexture != null) mechanismTexture.Release();
        if (cameraData != null) cameraData.renderPostProcessing = previousPostProcessing;
    }
}
