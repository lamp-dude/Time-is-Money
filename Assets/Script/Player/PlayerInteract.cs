using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteract: MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float interactDistance = 5f;
    [SerializeField] private float casinoInteractionDistance = 8f;
    [SerializeField] private GameObject interactionPrompt;
    [SerializeField] private GameObject GearUI;
    [SerializeField] private PlayerController playerController;
    [SerializeField] private GameObject crosshair;

    private GameObject currentInteractable;
    private bool isInteracting;
    private PlayerDialogue dialogue;
    private NPCDialogue npcTarget;

    void Start()
    {
        dialogue = GetComponent<PlayerDialogue>();
        if (interactionPrompt != null) interactionPrompt.SetActive(false);
    }

    void Update()
    {
        if (Keyboard.current == null) return;

        if (isInteracting) return;
        if (dialogue != null && dialogue.IsTalking)
        {
            interactionPrompt.SetActive(false);
            return;
        }

        CheckForInteractable();

        if ((currentInteractable != null || npcTarget != null) &&
            Keyboard.current.eKey.wasPressedThisFrame)
        {
            if (npcTarget != null) dialogue.BeginDialogue(npcTarget);
            else Interact();
        }
    }

    void CheckForInteractable()
    {
        currentInteractable = null;
        npcTarget = null;

        if (playerCamera == null)
        {
            if (interactionPrompt != null) interactionPrompt.SetActive(false);
            return;
        }

        Ray ray = new Ray(
            playerCamera.transform.position,
            playerCamera.transform.forward
        );

        // Puzzle and interaction volumes may be triggers.  Explicitly include them so
        // gameplay does not depend on the project's global Queries Hit Triggers setting.
        RaycastHit[] hits = Physics.RaycastAll(
            ray,
            Mathf.Max(interactDistance, casinoInteractionDistance),
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));

        foreach (RaycastHit hit in hits)
        {
            // Dialogue owns the shared prompt while looking at an NPC.
            NPCDialogue npc = hit.collider.GetComponentInParent<NPCDialogue>();
            if (hit.distance <= interactDistance && dialogue != null && npc != null &&
                (PokerRoomProgression.Current == null || PokerRoomProgression.Current.CanTalk(npc.gameObject)))
            {
                npcTarget = npc;
                break;
            }

            if (hit.distance <= casinoInteractionDistance && CasinoHallProgression.Current != null &&
                CasinoHallProgression.Current.TryGetWorldInteraction(hit.collider.transform, out currentInteractable))
            {
                // CasinoHallProgression owns the puzzle props and their linear gates.
                break;
            }
            if (hit.distance <= casinoInteractionDistance && PokerRoomProgression.Current != null &&
                PokerRoomProgression.Current.TryGetWorldInteraction(hit.collider.transform, out currentInteractable))
                break;
            if (hit.distance <= interactDistance && hit.collider.CompareTag("Interactable") &&
                CasinoHallProgression.Current == null && PokerRoomProgression.Current == null)
            {
                currentInteractable = hit.collider.gameObject;
                break;
            }
        }

        if (interactionPrompt != null)
            interactionPrompt.SetActive(currentInteractable != null || npcTarget != null);
    }

    void Interact()
    {
        if (CasinoHallProgression.Current != null &&
            CasinoHallProgression.Current.TryBeginWorldInteraction(currentInteractable))
            return;
        if (PokerRoomProgression.Current != null &&
            PokerRoomProgression.Current.TryBeginWorldInteraction(currentInteractable))
            return;

        if (GearUI == null) return;

        isInteracting = true;

        if (interactionPrompt != null) interactionPrompt.SetActive(false);
        GearUI.SetActive(true);

        if (playerController != null) playerController.enabled = false;
        if (crosshair != null) crosshair.SetActive(false);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void CloseInteraction()
    {
        if (GearUI != null) GearUI.SetActive(false);
        SetInteractionMode(false);
    }

    public void SetInteractionMode(bool active)
    {
        isInteracting = active;
        currentInteractable = null;
        if (interactionPrompt != null) interactionPrompt.SetActive(false);

        if (playerController != null) playerController.enabled = !active;
        if (crosshair != null) crosshair.SetActive(!active);

        Cursor.lockState = active ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = active;
    }
}
