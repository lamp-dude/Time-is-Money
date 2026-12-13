using UnityEngine;

public class Gear : MonoBehaviour
{

    [SerializeField] int gearTeeth = 10;
    [SerializeField] public Gear gearInput;
    [SerializeField] private bool stacked;
    private Gear rootGear;
    private GearInput rootGearInput;
    private bool drive = false;
    private bool initialized = false;
    private float cachedRatio = 1f;



    public Gear GetRootGear()
    {
        return rootGear;
    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Awake()
    {
        drive = !gearInput; // player can move the gear if there is no other input
        Initialize();
    }
    void Start()
    {
        rootGearInput = rootGear.gameObject.GetComponent<GearInput>();
    }

    // Update is called once per frame
    void Update()
    {
        if (!drive && rootGearInput.angularVelocity != 0 && gearInput.enabled)
        {
            transform.Rotate(
            0f,
             cachedRatio * rootGearInput.angularVelocity * Time.deltaTime,
            0f);
        }
    }
    void Initialize() //VERY BAD, NEED TO BE BETTER
    {
        if (initialized) return;
        if (gearInput == null)
        {
            rootGear = this;
            cachedRatio = 1f;
            return;
        }
        gearInput.Initialize();
        rootGear = gearInput.rootGear;
        if (!stacked)
            cachedRatio = -1 * (gearInput.gearTeeth * 1f / gearTeeth)*gearInput.cachedRatio;
        else
            cachedRatio = gearInput.cachedRatio;
        // -1 for rotation direction, 
        initialized = true;
    }
}

