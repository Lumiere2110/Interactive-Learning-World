using System.Collections.Generic;
using UnityEngine;

namespace ILW.Visualization.LowPoly
{
    /// <summary>
    /// コードで作った Mesh の持ち主。GameObject を消しても Mesh は残るので、持ち主が消えるときに一緒に消す。
    /// 持ち主は、渡すときに表示中（activeInHierarchy）であること。一度も表示されなかった物は Unity が OnDestroy を呼ばない。
    /// 共有の Mesh（static に持つものや、ほかの物も使うもの）は渡さない。
    /// </summary>
    public sealed class OwnedMeshes : MonoBehaviour
    {
        private readonly List<Mesh> meshes = new List<Mesh>();

        /// <summary>mesh を owner と同じ寿命にして、そのまま返す。</summary>
        public static Mesh Own(GameObject owner, Mesh mesh)
        {
            if (!owner.TryGetComponent<OwnedMeshes>(out var holder)) holder = owner.AddComponent<OwnedMeshes>();
            holder.meshes.Add(mesh);
            return mesh;
        }

        private void OnDestroy()
        {
            foreach (var m in meshes) if (m != null) Destroy(m);
            meshes.Clear();
        }
    }
}
