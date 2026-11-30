using System;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Rescue.EditorTools
{
    [InitializeOnLoad]
    public static class McpAutoConnect
    {
        static double _nextTry;
        static bool _connecting;

        static McpAutoConnect()
        {
            EditorApplication.update += Tick;
        }

        static async void Tick()
        {
            if (Application.isBatchMode || _connecting) return;
            if (EditorApplication.timeSinceStartup < _nextTry) return;
            _nextTry = EditorApplication.timeSinceStartup + 3.0;
            try
            {
                var loc = Type.GetType("MCPForUnity.Editor.Services.MCPServiceLocator, MCPForUnity.Editor");
                if (loc == null) return;
                var bridge = loc.GetProperty("Bridge", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                if (bridge == null) return;
                var runningProp = bridge.GetType().GetProperty("IsRunning", BindingFlags.Public | BindingFlags.Instance);
                if (runningProp != null && runningProp.GetValue(bridge) is bool running && running) return;
                var startMethod = bridge.GetType().GetMethod("StartAsync", Type.EmptyTypes);
                if (startMethod == null) return;
                _connecting = true;
                if (startMethod.Invoke(bridge, null) is Task<bool> t)
                {
                    bool ok = await t;
                    if (ok) Debug.Log("[McpAutoConnect] HTTP session connected.");
                }
            }
            catch
            {
                // Ignore transient startup state
            }
            finally
            {
                _connecting = false;
            }
        }
    }
}
