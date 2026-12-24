#if !ENABLE_IL2CPP
using System;
using System.Reflection;
using ConceptHaus.Fighting.Sim;
using ConceptHaus.Fighting.View;
using UnityEngine;

namespace ConceptHaus.Fighting.Game
{
    /// <summary>
    /// With Mono every method is compiled when it is first called, and the first special of a match calls a lot of them in one
    /// picture. This has the fight's code compiled while the first scene loads, about 0.15 s; asking for the function pointer does it
    /// (RuntimeHelpers.PrepareMethod does nothing in Unity). IL2CPP builds are compiled already.
    /// </summary>
    static class CodeWarmUp
    {
        const BindingFlags Own = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Run()
        {
            foreach (var assembly in new[] { typeof(Simulation).Assembly, typeof(EventPlayer).Assembly, typeof(MatchRunner).Assembly })
                foreach (var type in assembly.GetTypes())
                {
                    if (type.ContainsGenericParameters || type.IsInterface) continue;
                    foreach (var method in type.GetMethods(Own))
                    {
                        if (method.IsAbstract || method.ContainsGenericParameters || method.GetMethodBody() == null) continue;
                        try { method.MethodHandle.GetFunctionPointer(); }
                        catch (Exception e) { Debug.LogWarning($"{type.Name}.{method.Name} was not prepared: {e.Message}"); }
                    }
                }
        }
    }
}
#endif
