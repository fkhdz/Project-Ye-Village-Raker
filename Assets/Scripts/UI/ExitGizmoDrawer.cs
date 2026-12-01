using UnityEngine;

// Menggambar Gizmo kotak batas area keluar zona pada Scene View Editor.
public class ExitGizmoDrawer : MonoBehaviour
{
    [HideInInspector]
    public Color gizmoColor = new Color(0.2f, 0.4f, 1f, 0.35f);

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        BoxCollider col = GetComponent<BoxCollider>();
        if (col == null) return;

        Gizmos.color = gizmoColor;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(col.center, col.size);

        Color filled = gizmoColor;
        filled.a = 0.1f;
        Gizmos.color = filled;
        Gizmos.DrawCube(col.center, col.size);
    }

    private void OnDrawGizmosSelected()
    {
        BoxCollider col = GetComponent<BoxCollider>();
        if (col == null) return;

        Gizmos.color = gizmoColor;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(col.center, col.size);
    }
#endif
}
