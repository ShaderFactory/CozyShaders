using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Turns the sun around its local X axis to run a simple day/night cycle.
    /// </summary>
    public class SimpleSunRotate : MonoBehaviour
    {
        [Tooltip("Degrees per second.")]
        [SerializeField] private float speed = 10f;

        /// <summary>
        /// 0 at night, 1 at noon (sun pointing straight down).
        /// Note: MainLightDirection uses the opposite convention (1 at night).
        /// </summary>
        public float DayNightRatio;

        private void Update()
        {
            transform.Rotate(Vector3.right * speed * Time.deltaTime);

            DayNightRatio = Mathf.Clamp01(Vector3.Dot(transform.forward, Vector3.down) * 0.5f + 0.5f);
        }
    }
}
