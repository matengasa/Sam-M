using Unity.Cinemachine;
using UnityEngine;

namespace FerryRush
{
    // Picks the live Cinemachine camera from run state: a slow orbit behind the title, the
    // tilted gameplay view while playing. Cinemachine blends between them.
    public class CameraDirector : MonoBehaviour
    {
        public CinemachineCamera gameplayCam;
        public CinemachineCamera titleCam;
        public Transform titlePivot;
        public float orbitDegreesPerSecond = 5f;

        void Start()
        {
            var loop = GameLoop.Instance;
            loop.StateChanged += Apply;
            Apply(loop.State);
        }

        void OnDestroy()
        {
            if (GameLoop.Instance) GameLoop.Instance.StateChanged -= Apply;
        }

        void Apply(RunState s)
        {
            bool title = s == RunState.Ready;
            titleCam.Priority = title ? 20 : 0;
            gameplayCam.Priority = 10;
        }

        void Update()
        {
            if (titlePivot) titlePivot.Rotate(0f, orbitDegreesPerSecond * Time.unscaledDeltaTime, 0f, Space.World);
        }
    }
}
