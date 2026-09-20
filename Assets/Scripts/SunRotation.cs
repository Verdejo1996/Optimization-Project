using UnityEngine;

/// <summary>
/// Rota una luz direccional de forma continua para simular el paso del día.
/// </summary>
public sealed class SunRotation : MonoBehaviour
{
    [Tooltip("Grados que rota el sol por segundo. Un valor negativo invierte el ciclo.")]
    [SerializeField] private float rotationSpeed = 5f;

    private void Update()
    {
        transform.Rotate(Vector3.right, rotationSpeed * Time.deltaTime, Space.Self);
    }
}
