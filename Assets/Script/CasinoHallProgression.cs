using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class CasinoHallProgression : MonoBehaviour
{
    public static CasinoHallProgression Current { get; private set; }

    [Header("Existing puzzle prefabs, in story order")]
    [SerializeField] private GameObject[] puzzlePrefabs;
    [SerializeField] private TextMeshProUGUI textbox;

    private enum Step
    {
        SecurityIntroduction,
        CashRegister,
        SecurityToken,
        SecurityBox,
        SecurityFarewell,
        BartenderIntroduction,
        BarPuzzle,
        Roulette,
        SlotMachines,
        PokerDeck,
        PokerChallenge,
        Complete
    }

    private enum WorldTarget { CashRegister, Safety, DrinkDispenser, Roulette, SlotMachines }

    private readonly Dictionary<WorldTarget, Transform> worldTargets = new();
    private readonly Dictionary<GameObject, string> npcRoles = new();
    private Transform pokerRoomBarrier;
    private Step step = Step.SecurityIntroduction;
    private GameObject activePuzzle;
    private PuzzleManager activePuzzleManager;
    private Canvas overlayCanvas;
    private Volume blurVolume;
    private UniversalAdditionalCameraData cameraData;
    private bool previousPostProcessing;
    private bool storyOpen;
    private bool bartenderRewardPending;
    private bool bartenderRewardSeen;
    private bool johnIntroduced;
    private bool slotSolved;
    public bool IsPuzzleOpen => activePuzzle != null || storyOpen;
    public bool PokerRoomUnlocked => step == Step.Complete;
    private bool finishingPuzzle;
    private Camera mechanismCamera;
    private RenderTexture mechanismTexture;

    [Header("Camera-anchored puzzle presentation")]
    [SerializeField] private float puzzleCameraDistance = 1.25f;
    [SerializeField] private float puzzleGearScale = 0.012f;
    [SerializeField] private Vector3 puzzleCameraOffset = new(0f, -0.12f, 0f);

    private void Awake()
    {
        if (Current != null && Current != this)
        {
            Destroy(gameObject);
            return;
        }

        Current = this;
    }

    private void Start()
    {
        if (!SceneManager.GetActiveScene().name.Equals("CasinoHall", StringComparison.OrdinalIgnoreCase))
        {
            enabled = false;
            return;
        }

        BindCasinoHall();
        SetObjective("Talk to the security guy.");
    }

    private void Update()
    {
        if (activePuzzle != null && !finishingPuzzle && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            ClosePuzzle();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
        RestoreBackground();
    }

    private void BindCasinoHall()
    {
        Transform pokerRoom = FindNamedTransform("Poker room");
        pokerRoomBarrier = pokerRoom != null ? pokerRoom.Find("VelvetPost_PokerRoom") : null;
        RegisterTarget(WorldTarget.CashRegister, "cashregister_LOD0");
        RegisterTarget(WorldTarget.Safety, "safety_LOD0");
        RegisterTarget(WorldTarget.DrinkDispenser, "drinkdispensermachine_LOD0");
        RegisterTarget(WorldTarget.Roulette, "roulette_LOD0");
        RegisterTarget(WorldTarget.SlotMachines, "SlotMachines");

        RegisterNpc("security", "securityguy_LOD0");
        RegisterNpc("bartender", "bartender_LOD0");
        RegisterNpc("dealer", "pokerdealer_LOD0");
        RegisterNpc("john", "john_LOD0");
        RegisterNpc("clerk", "clerk_LOD0");
    }

    private void RegisterTarget(WorldTarget target, params string[] names)
    {
        Transform found = FindNamedTransform(names);
        if (found == null) return;
        worldTargets[target] = found;
        if (target == WorldTarget.Roulette) EnsureRouletteCollider(found);
    }

    private static void EnsureRouletteCollider(Transform roulette)
    {
        if (roulette == null || roulette.GetComponent<BoxCollider>() != null) return;

        Renderer[] renderers = roulette.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds worldBounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers) worldBounds.Encapsulate(renderer.bounds);

        Bounds localBounds = new Bounds(roulette.InverseTransformPoint(worldBounds.center), Vector3.zero);
        Vector3 extents = worldBounds.extents;
        for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                    localBounds.Encapsulate(roulette.InverseTransformPoint(
                        worldBounds.center + Vector3.Scale(extents, new Vector3(x, y, z))));

        BoxCollider collider = roulette.gameObject.AddComponent<BoxCollider>();
        collider.center = localBounds.center;
        collider.size = localBounds.size + new Vector3(0.1f, 0.1f, 0.1f);
    }

    private void RegisterNpc(string role, string name)
    {
        Transform found = FindNamedTransform(name);
        if (found == null) return;

        NPCDialogue dialogue = found.GetComponent<NPCDialogue>();
        if (dialogue == null) dialogue = found.gameObject.AddComponent<NPCDialogue>();
        if (found.GetComponentInChildren<Collider>() == null)
        {
            CapsuleCollider collider = found.gameObject.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 1f, 0f);
            collider.height = 2f;
            collider.radius = 0.45f;
        }
        npcRoles[found.gameObject] = role;
    }

    private static Transform FindNamedTransform(params string[] names)
    {
        Transform[] transforms = FindObjectsByType<Transform>(FindObjectsSortMode.None);
        foreach (string name in names)
        {
            foreach (Transform candidate in transforms)
            {
                if (candidate.name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }
        }
        return null;
    }

    public bool TryGetWorldInteraction(Transform hit, out GameObject target)
    {
        if (step == Step.SlotMachines && johnIntroduced && !slotSolved && IsSlotMachine(hit))
        {
            target = worldTargets.TryGetValue(WorldTarget.SlotMachines, out Transform slots) ? slots.gameObject : hit.gameObject;
            return true;
        }
        foreach (KeyValuePair<WorldTarget, Transform> entry in worldTargets)
        {
            if (entry.Value != null &&
                (hit == entry.Value || hit.IsChildOf(entry.Value) || entry.Value.IsChildOf(hit)))
            {
                bool available = IsTargetAvailable(entry.Key);
                target = available ? entry.Value.gameObject : null;
                return available;
            }
        }

        target = null;
        return false;
    }

    public bool TryBeginWorldInteraction(GameObject target)
    {
        if (IsPuzzleOpen) return true;
        if (step == Step.SlotMachines && johnIntroduced && !slotSolved && target != null && IsSlotMachine(target.transform))
        {
            BeginPuzzle(4);
            return true;
        }
        foreach (KeyValuePair<WorldTarget, Transform> entry in worldTargets)
        {
            if (entry.Value != null && entry.Value.gameObject == target && IsTargetAvailable(entry.Key))
            {
                int index = entry.Key switch
                {
                    WorldTarget.CashRegister => 0,
                    WorldTarget.Safety => 1,
                    WorldTarget.DrinkDispenser => 2,
                    WorldTarget.Roulette => 3,
                    WorldTarget.SlotMachines => 4,
                    _ => -1
                };
                if (index == 3) StartCoroutine(OpenWorldPuzzle(index));
                else BeginPuzzle(index);
                return true;
            }
        }
        return false;
    }

    public void PrepareNpcDialogue(GameObject npc, NPCDialogue dialogue)
    {
        if (!npcRoles.TryGetValue(npc, out string role)) return;

        dialogue.dialogueLines = role switch
        {
            "security" => SecurityLines(),
            "bartender" => BartenderLines(),
            "dealer" => DealerLines(),
            "john" => JohnLines(),
            "clerk" => new[] { "Help...", "Call the police..." },
            _ => dialogue.dialogueLines
        };
    }

    public void DialogueFinished(GameObject npc)
    {
        if (IsPuzzleOpen) return;
        if (!npcRoles.TryGetValue(npc, out string role)) return;

        if (role == "security")
        {
            if (step == Step.SecurityIntroduction)
            {
                step = Step.CashRegister;
                SetObjective("Interact with the cash register.");
            }
            else if (step == Step.SecurityToken)
            {
                step = Step.SecurityBox;
                SetObjective("Interact with the safe.");
            }
            else if (step == Step.SecurityFarewell)
            {
                step = Step.BartenderIntroduction;
                SetObjective("Talk to the bartender.");
            }
            return;
        }

        if (role == "bartender" && step == Step.BartenderIntroduction)
        {
            step = Step.BarPuzzle;
            SetObjective("Interact with the drink dispenser.");
            return;
        }
        if (role == "bartender" && bartenderRewardPending)
        {
            bartenderRewardPending = false;
            bartenderRewardSeen = true;
        }
        if (role == "john" && step == Step.SlotMachines)
        {
            if (slotSolved) { step = Step.PokerDeck; SetObjective("Deck acquired. Talk to the poker dealer."); }
            else { johnIntroduced = true; SetObjective("Unlock any slot machine."); }
        }

        if (role == "dealer" && (step == Step.PokerDeck || step == Step.PokerChallenge))
        {
            step = Step.PokerChallenge;
            BeginPuzzle(5);
        }
    }

    private string[] SecurityLines() => step switch
    {
        Step.SecurityIntroduction => new[]
        {
            "Finally! Took you long enough.",
            "We got a little situation here.",
            "I need a special token from the clerk, but she locked it inside her cash register.",
            "No! Why would I shoot her!",
            "Can you help me figure out that mechanism?",
            "Shhhhh... we never had this conversation."
        },
        Step.SecurityToken => new[]
        {
            "I knew I could count on you! Hey, come help me with this box. There are more tokens inside."
        },
        Step.SecurityBox => new[] { "Why are you staring at me? Let's try this box again." },
        Step.SecurityFarewell => new[]
        {
            "Beautiful! The good stuff is all in the boss's lounge, just past the poker room.",
            "Anyway, imma head out now. You got this!",
            "Remember! Time is Money!"
        },
        _ => new[] { "Chop-chop! We haven't got all night!" }
    };

    private string[] BartenderLines() => bartenderRewardPending ? new[]
    {
        "Would you look at that! ",
        "Here, take some tokens and white monsters. On the house.",
        "You wanna get into the poker room?",
        "You'll have to impress the poker dealer first."
    } : bartenderRewardSeen ? new[] { "You'll have to impress the poker dealer first." } : step == Step.BarPuzzle ? new[] { "Mind taking a look at the drink dispenser?" } : new[]
    {
        "Wow! A new face! Fancy a Monster Energy cocktail?",
        "No? Your loss.",
        "Did you know that the security guy is actually a thief?",
        "He stole my limited-edition Roblex!",
        "Anyway, this energy drink dispenser has been jammed all week. ",
        "Mind taking a look?"
    };

    private string[] DealerLines() => step == Step.Complete
        ? new[] { "WHAT?! That was FAST!", "Alright, alright. You've earned your place. Go on in." }
        : step == Step.PokerChallenge ? new[] { "Unlucky! Wanna try again?" }
        : step < Step.PokerDeck
        ? new[] { "Interested in entering our exclusive poker room?", "Unfortunately, I don't have any cards.", "You know that security guy who just left?", "Absolute thief. Stole my entire deck!" }
        : new[] { "Oh! You found them! At the Entrance? I knew it!", "Well, I don't let just anyone into the poker room. How about a little competition?" };

    private string[] JohnLines() => slotSolved ? new[]
    {
        "YOOOO! You're actually insane!", "Imma go get another Monster.",
        "Oh, by the way, you want this deck of cards? Found it at the entrance earlier."
    } : johnIntroduced ? new[] { "Can you help me get the tokens in any slot machine?" } : new[]
    {
        "Bro. I lost my fifty-fifty again.", "You got any tokens? Or a White Monster?",
        "That's all you've got? Bruh.",
        "Whatever. Can you just help me get the tokens in the slot machines?"
    };

    private static bool IsSlotMachine(Transform candidate)
    {
        for (Transform current = candidate; current != null; current = current.parent)
            if (current.name.StartsWith("slotmachine", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private bool IsTargetAvailable(WorldTarget target) =>
        (target == WorldTarget.CashRegister && step == Step.CashRegister) ||
        (target == WorldTarget.Safety && step == Step.SecurityBox) ||
        (target == WorldTarget.DrinkDispenser && step == Step.BarPuzzle) ||
        (target == WorldTarget.Roulette && step == Step.Roulette) ||
        (target == WorldTarget.SlotMachines && step == Step.SlotMachines && johnIntroduced && !slotSolved);

    private void BeginPuzzle(int index)
    {
        GameObject puzzlePrefab = index >= 0 && index < puzzlePrefabs.Length
            ? puzzlePrefabs[index]
            : null;

        if (activePuzzle != null) return;
        if (puzzlePrefab == null)
        {
            Debug.LogError($"Casino puzzle {index + 1} is not assigned.", this);
            return;
        }

        activePuzzle = Instantiate(puzzlePrefab);
        activePuzzle.name = $"Active Puzzle {index + 1}";
        Camera puzzleCamera = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
        // Render the original mechanism in isolation, preserving all authored transforms.
        activePuzzle.transform.position = new Vector3(0f, -10000f, 0f);
        activePuzzle.transform.rotation = Quaternion.identity;
        SetLayerRecursively(activePuzzle.transform, LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 5);

        foreach (Canvas canvas in activePuzzle.GetComponentsInChildren<Canvas>(true))
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 1000;
            canvas.transform.localScale = Vector3.one;
        }

        CreateModalBackdrop(index + 1);
        CreateMechanismView();
        FindFirstObjectByType<PlayerInteract>()?.SetInteractionMode(true);
        activePuzzleManager = activePuzzle.GetComponentInChildren<PuzzleManager>();
        if (activePuzzleManager != null) activePuzzleManager.Submitted += PuzzleSubmitted;
    }

    // Keep the prefab's gear hierarchy untouched: its scripts rotate around those original pivots.
    private void PositionPuzzleForCamera(Transform puzzleRoot)
    {
        // Do not center from renderer bounds. The bounds move as a gear spins,
        // which would incorrectly move the complete puzzle and its pivot.
        puzzleRoot.localPosition = puzzleCameraOffset + Vector3.forward * puzzleCameraDistance;
        puzzleRoot.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        puzzleRoot.localScale = Vector3.one * puzzleGearScale;
    }

    private static void RecenterGearMeshesOnTheirPivots(Transform puzzleRoot)
    {
        foreach (Gear gear in puzzleRoot.GetComponentsInChildren<Gear>(true))
        {
            List<Transform> visualRoots = new List<Transform>();
            foreach (Transform child in gear.transform)
            {
                if (child.GetComponent<Gear>() == null && child.GetComponentInChildren<Renderer>(true) != null)
                    visualRoots.Add(child);
            }

            if (visualRoots.Count == 0) continue;

            Bounds bounds = visualRoots[0].GetComponentInChildren<Renderer>(true).bounds;
            for (int i = 1; i < visualRoots.Count; i++)
            {
                foreach (Renderer renderer in visualRoots[i].GetComponentsInChildren<Renderer>(true))
                    bounds.Encapsulate(renderer.bounds);
            }

            Vector3 meshCenterAtPivot = gear.transform.InverseTransformPoint(bounds.center);
            foreach (Transform visualRoot in visualRoots)
                visualRoot.localPosition -= meshCenterAtPivot;
        }
    }

    private void PuzzleSubmitted(PuzzleManager puzzle)
    {
        if (finishingPuzzle || puzzle != activePuzzleManager) return;
        finishingPuzzle = true;
        StartCoroutine(FinishPuzzle(puzzle.LastScore));
    }

    private IEnumerator FinishPuzzle(int score)
    {
        yield return new WaitForSecondsRealtime(0.35f);
        bool success = score >= 40;
        ClosePuzzle();

        if (!success)
        {
            SetObjective("Puzzle retry available.");
            yield break;
        }

        switch (step)
        {
            case Step.CashRegister:
                step = Step.SecurityToken;
                SetObjective("Security token acquired. Talk to the security guy.");
                break;
            case Step.SecurityBox:
                step = Step.SecurityFarewell;
                SetObjective("More tokens acquired. Talk to the security guy.");
                break;
            case Step.BarPuzzle:
                step = Step.Roulette;
                bartenderRewardPending = true;
                SetObjective("White Monsters and tokens acquired. Inspect the roulette table.");
                break;
            case Step.Roulette:
                step = Step.SlotMachines;
                yield return ShowStory(new[] { "Player: Who designs furniture like this?" });
                SetObjective("Talk to John by the slot machines.");
                break;
            case Step.SlotMachines:
                slotSolved = true;
                SetObjective("Talk to John to get the deck of cards.");
                break;
            case Step.PokerChallenge:
                step = Step.Complete;
                if (pokerRoomBarrier != null) pokerRoomBarrier.gameObject.SetActive(false);
                SetObjective("Enter the poker room and talk to the guest at the poker table.");
                break;
        }
    }

    private IEnumerator OpenWorldPuzzle(int index)
    {
        if (index == 3)
            yield return ShowStory(new[] { "Player: Free tokens? How convenient.", "Player: Wait... they're attached to the table?", "Player: Why do they rotate?" });
        BeginPuzzle(index);
    }

    private IEnumerator ShowStory(string[] lines)
    {
        storyOpen = true;
        FindFirstObjectByType<PlayerInteract>()?.SetInteractionMode(true);
        var root = new GameObject("Story Dialogue", typeof(Canvas), typeof(CanvasScaler));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1100;
        root.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        root.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080);
        var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(root.transform, false);
        var rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(.12f, .08f);
        rect.anchorMax = new Vector2(.88f, .30f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = new Color(.03f, .02f, .04f, .96f);
        var label = new GameObject("Line", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(panel.transform, false);
        var text = label.GetComponent<TextMeshProUGUI>();
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(28, 16);
        text.rectTransform.offsetMax = new Vector2(-28, -16);
        text.fontSize = 30;
        text.font = NPCDialogue.PixelFont;
        text.alignment = TextAlignmentOptions.Center;
        foreach (string line in lines)
        {
            text.text = line;
            yield return null;
            while (Keyboard.current == null || !Keyboard.current.spaceKey.wasPressedThisFrame) yield return null;
        }
        Destroy(root);
        storyOpen = false;
        FindFirstObjectByType<PlayerInteract>()?.SetInteractionMode(false);
    }

    private void ClosePuzzle()
    {
        finishingPuzzle = false;
        if (mechanismCamera != null) Destroy(mechanismCamera.gameObject);
        mechanismCamera = null;
        if (mechanismTexture != null) { mechanismTexture.Release(); Destroy(mechanismTexture); }
        mechanismTexture = null;
        if (activePuzzleManager != null) activePuzzleManager.Submitted -= PuzzleSubmitted;
        activePuzzleManager = null;
        if (activePuzzle != null)
        {
            activePuzzle.SetActive(false);
            Destroy(activePuzzle);
        }
        activePuzzle = null;
        if (overlayCanvas != null) Destroy(overlayCanvas.gameObject);
        overlayCanvas = null;
        RestoreBackground();
        FindFirstObjectByType<PlayerInteract>()?.SetInteractionMode(false);
    }

    private void CreateMechanismView()
    {
        Renderer[] meshes = activePuzzle.GetComponentsInChildren<Renderer>();
        if (meshes.Length == 0) return;
        Bounds bounds = meshes[0].bounds;
        foreach (Renderer mesh in meshes) bounds.Encapsulate(mesh.bounds);
        mechanismTexture = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32);
        mechanismTexture.Create();
        mechanismCamera = new GameObject("Mechanism Camera", typeof(Camera)).GetComponent<Camera>();
        mechanismCamera.orthographic = true;
        mechanismCamera.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.z) * 1.5f;
        mechanismCamera.transform.position = bounds.center + Vector3.up * (bounds.size.y + 100f);
        mechanismCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        mechanismCamera.nearClipPlane = 0.01f;
        mechanismCamera.farClipPlane = bounds.size.y + 200f;
        mechanismCamera.clearFlags = CameraClearFlags.SolidColor;
        mechanismCamera.backgroundColor = Color.clear;
        mechanismCamera.cullingMask = 1 << LayerMask.NameToLayer("UI");
        mechanismCamera.targetTexture = mechanismTexture;
        var view = new GameObject("Mechanism View", typeof(RectTransform), typeof(RawImage));
        view.transform.SetParent(overlayCanvas.transform, false);
        RectTransform rect = view.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(650f, 650f);
        view.GetComponent<RawImage>().texture = mechanismTexture;
        view.GetComponent<RawImage>().raycastTarget = false;
    }

    private void CreateModalBackdrop(int puzzleNumber)
    {
        GameObject root = new GameObject("Puzzle Modal Backdrop", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        overlayCanvas = root.GetComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = 900;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject tint = new GameObject("Tint", typeof(RectTransform), typeof(Image));
        tint.transform.SetParent(root.transform, false);
        RectTransform tintRect = tint.GetComponent<RectTransform>();
        tintRect.anchorMin = Vector2.zero;
        tintRect.anchorMax = Vector2.one;
        tintRect.offsetMin = Vector2.zero;
        tintRect.offsetMax = Vector2.zero;
        Image tintImage = tint.GetComponent<Image>();
        tintImage.color = new Color(0.025f, 0.012f, 0.055f, 0.8f);
        tintImage.raycastTarget = false;

        Camera camera = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
        if (camera == null) return;
        cameraData = camera.GetComponent<UniversalAdditionalCameraData>();
        if (cameraData != null)
        {
            previousPostProcessing = cameraData.renderPostProcessing;
            cameraData.renderPostProcessing = true;
        }

        GameObject volumeObject = new GameObject("Puzzle Background Blur", typeof(Volume));
        blurVolume = volumeObject.GetComponent<Volume>();
        blurVolume.isGlobal = true;
        blurVolume.priority = 100f;
        blurVolume.weight = 1f;
        blurVolume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        DepthOfField depthOfField = blurVolume.profile.Add<DepthOfField>(true);
        depthOfField.mode.Override(DepthOfFieldMode.Gaussian);
        depthOfField.gaussianStart.Override(0.1f);
        depthOfField.gaussianEnd.Override(1.2f);
        depthOfField.gaussianMaxRadius.Override(1f);
    }

    private void RestoreBackground()
    {
        if (blurVolume != null)
        {
            if (blurVolume.profile != null) Destroy(blurVolume.profile);
            Destroy(blurVolume.gameObject);
        }
        blurVolume = null;
        if (cameraData != null) cameraData.renderPostProcessing = previousPostProcessing;
        cameraData = null;
    }

    private static void SetLayerRecursively(Transform target, int layer)
    {
        target.gameObject.layer = layer;
        foreach (Transform child in target) SetLayerRecursively(child, layer);
    }

    private void SetObjective(string message)
    {
        textbox.text = "Task \n*" + message;
    }

    public void SetPokerRoomObjective(string message)
    {
        if (PokerRoomUnlocked) SetObjective(message);
    }
}
