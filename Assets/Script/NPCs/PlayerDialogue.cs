using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerDialogue : MonoBehaviour
{
    public Camera playerCamera;
    public float interactDistance = 5f;
    public PlayerController playerController;
    public GameObject crosshair;
    public GameObject interactionPrompt;
    private NPCDialogue currentNPC;
    private bool isTalking;
    public bool IsTalking => isTalking;
    public bool HasTarget => currentNPC != null;

    void Awake()
    {
        interactionPrompt.SetActive(false);
    }

    void LateUpdate()
    {
        if (Keyboard.current == null) return;
        if ((CasinoHallProgression.Current != null && CasinoHallProgression.Current.IsPuzzleOpen) ||
            (PokerRoomProgression.Current != null && PokerRoomProgression.Current.IsPuzzleOpen))
        {
            interactionPrompt.SetActive(false);
            return;
        }

        if (isTalking)
        {
            if (currentNPC == null || !currentNPC.isActiveAndEnabled || Keyboard.current.escapeKey.wasPressedThisFrame ||
                Vector3.Distance(transform.position, currentNPC.transform.position) > interactDistance + 1f)
            {
                EndDialogue();
                return;
            }
            if (currentNPC != null && Keyboard.current.spaceKey.wasPressedThisFrame)
                currentNPC.NextLine();

            return;
        }

        // PlayerInteract owns target selection and the shared E prompt.
    }

    public void BeginDialogue(NPCDialogue npc)
    {
        if (isTalking || npc == null) return;
        currentNPC = npc;
        isTalking = true;
        interactionPrompt.SetActive(false);
        npc.StartDialogue();
    }

    public void EndDialogue()
    {
        if (currentNPC != null) currentNPC.Close();
        isTalking = false;
        currentNPC = null;
    }

    void OnDisable() => EndDialogue();
}
