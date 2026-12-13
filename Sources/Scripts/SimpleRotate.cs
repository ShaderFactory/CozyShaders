using UnityEngine;

namespace ShaderFactory.CozyShaders
{
    /// <summary>
    /// Spins the object at a constant speed. Handy for sample scenes and props.
    /// </summary>
    public class SimpleRotate : MonoBehaviour
    {
        [Tooltip("Degrees per second around each local axis.")]
        public Vector3 rotation = new Vector3(0f, 10f, 0f);

        private void Update()
        {
            transform.Rotate(rotation * Time.deltaTime);
        }
    }
}
