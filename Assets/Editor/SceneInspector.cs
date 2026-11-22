using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MangoHeist.EditorTools
{
    public static class SceneInspector
    {
        public static string List3DObjects()
        {
            var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var sb = new System.Text.StringBuilder("[");
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (i > 0) sb.Append(",");
                sb.Append($"{{\"name\":\"{r.gameObject.name}\",\"active\":{r.gameObject.activeInHierarchy.ToString().ToLower()},\"pos\":\"{r.transform.position}\"}}");
            }
            sb.Append("]");
            return sb.ToString();
        }
    }
}
