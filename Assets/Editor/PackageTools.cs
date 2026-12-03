using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

// Instala el paquete de Unity Version Control (batchmode: -executeMethod PackageTools.AddVersionControl)
public static class PackageTools
{
    static AddRequest req;

    public static void AddVersionControl()
    {
        req = Client.Add("com.unity.collab-proxy");
        EditorApplication.update += Poll;
    }

    static void Poll()
    {
        if (!req.IsCompleted) return;
        EditorApplication.update -= Poll;
        if (req.Status == StatusCode.Success) Debug.Log("PKG OK " + req.Result.packageId);
        else Debug.Log("PKG FAIL " + req.Error.message);
        if (Application.isBatchMode) EditorApplication.Exit(req.Status == StatusCode.Success ? 0 : 1);
    }
}
