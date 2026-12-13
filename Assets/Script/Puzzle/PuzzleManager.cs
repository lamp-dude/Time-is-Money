
using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PuzzleManager : MonoBehaviour
{
    [SerializeField] public GearTimer timer;
    [SerializeField] private GearPosTrack[] targets;

    [SerializeField] private float accuracyFactor;
    [SerializeField] private float timeBonus;
    [SerializeField] private int maxScore;
    public static PuzzleManager Phil { get; private set; }
    [HideInInspector] public bool submitted;
    public int LastScore { get; private set; }
    public event Action<PuzzleManager> Submitted;
    private bool started;
    private int openedFrame;
    void Awake()
    {
        if (Phil != null && Phil != this)
        {
            Destroy(gameObject);
            return;
        }
        Phil = this;
        openedFrame = Time.frameCount;
    }
    void OnDestroy()
    {
        if (Phil == this) Phil = null;
    }
    void OnDisable()
    {
        if (Phil == this) Phil = null;
    }
    void Update()
    {
        if (submitted || Keyboard.current == null || Time.frameCount <= openedFrame + 1) return;
        if ((Keyboard.current.eKey.isPressed || Keyboard.current.qKey.isPressed) && !started)
        {
            StartTimer();
        }
        if (Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            SubmitPuzzle();
        }
    }
    internal void StartTimer()
    {
        if (started || submitted) return;
        started = true;
        timer.TimerStart();
    }
    internal void SubmitPuzzle()
    {
        if (submitted) return;
        submitted = true;
        timer.TimerStop();
        LastScore = CaclculateScore();
        Submitted?.Invoke(this);
        TokenCount.Tom.AddTokens(LastScore);
    }
    private float CalculateTotalAccuracy()
    {
        float accuracy = 0f;
        for (int i = 0; i < targets.Length; i++)
        {
            accuracy += targets[i].CalculateAccuracy();
        }
        accuracy /= targets.Length;
        return accuracy;
    }
    private int CaclculateScore()
    {
        float timeLeft = timer.GetTimeLeft();
        float timeLimit = timer.GetTimeLimit();
        float accuracy = CalculateTotalAccuracy();

        return Math.Min((int)(maxScore*Mathf.Pow(accuracy,accuracyFactor)*(1f+timeBonus*timeLeft/timeLimit)),maxScore);
        // base score = accuracy ^ factor   
        // multiply by time bonus
        // caps at maxScore
    } 
}
