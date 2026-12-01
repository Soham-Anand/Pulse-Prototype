using UnityEngine;

// Pre-warms all included shaders & GPU pipelines during the "Made with Unity" splash screen
// (BeforeSceneLoad) so first-launch standalone builds on macOS (Metal) and Windows (DirectX)
// render cleanly on frame 1 without HDR bloom/shader-compilation artifacts or mid-race hitches.
public static class PulseShaderWarmup
{
    private static bool warmedUp = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void WarmupBeforeSplashEnds()
    {
        if (warmedUp) return;
        warmedUp = true;

        // Touch pre-bundled runtime materials in Resources so their shaders are loaded before warmup
        Resources.Load<Material>("PulseParticleAlpha");
        Resources.Load<Material>("PulseParticleAdditive");
        Resources.Load<Material>("PulseSkyRef");

        Shader.WarmupAllShaders();
    }
}
