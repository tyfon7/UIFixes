using System;
using System.Reflection;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

#pragma warning disable SPT0013 // May or may not be enabled

public class TracePatch<T>(string method, Type[] parameters = null) : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(T), method, parameters);
    }

    [PatchPrefix]
    public static void Prefix(object[] __args, MethodBase __originalMethod)
    {
        Plugin.Instance.Log.LogInfo($"{typeof(T).Name}.{__originalMethod.Name}({string.Join(", ", __args)})");
    }
}