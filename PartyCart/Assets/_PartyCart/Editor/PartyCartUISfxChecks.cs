using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Re-runnable EditMode check for UI SFX config, bus routing, and pause safety.</summary>
public static class PartyCartUISfxChecks
{
    [MenuItem("Party Cart/Diagnostics/Check UI SFX Setup")]
    public static void Run()
    {
        GameObject managerGo = null;
        var originalSettings = PartyCartGameSettings.Current?.Copy();
        bool originalPause = AudioListener.pause;
        try
        {
            var config = Resources.Load<PartyCartUISfxConfig>(PartyCartUISfxConfig.ResourcePath);
            if (config == null) throw new InvalidOperationException("UISfxConfig.asset failed to load from Resources.");

            AssertClip(config.ResolvePrimary(), "SFX_UI_Click_Primary");
            AssertClip(config.ResolveStartRace(), "SFX_UI_Click_StartRace");
            AssertClip(config.ResolveSelect(), "SFX_UI_Click_Select");
            AssertClip(config.ResolveBack(), "SFX_UI_Click_Back");
            AssertClip(config.ResolveToggle(), "SFX_UI_Toggle_Switch");
            AssertClip(config.ResolvePurchaseSuccess(), "SFX_UI_Purchase_Success");
            AssertClip(config.ResolvePurchaseDenied(), "SFX_UI_Error_Denied");

            var mgr = PartyCartUISfxManager.EnsureInstance();
            managerGo = mgr.gameObject;
            var source = mgr.GetComponent<AudioSource>();
            var bus = mgr.GetComponent<PartyCartAudioBus>();
            if (source == null || !source.ignoreListenerPause || source.spatialBlend != 0f)
                throw new InvalidOperationException("UI SFX AudioSource must be 2D with ignoreListenerPause = true.");

            var channelField = typeof(PartyCartAudioBus).GetField("channel", BindingFlags.Instance | BindingFlags.NonPublic);
            var channel = channelField != null ? (PartyCartAudioBus.Channel)channelField.GetValue(bus) : PartyCartAudioBus.Channel.Music;
            if (bus == null || channel != PartyCartAudioBus.Channel.Effects)
                throw new InvalidOperationException("PartyCartUISfxManager must route through PartyCartAudioBus Channel.Effects.");

            AudioListener.pause = true;
            PartyCartUISfxManager.PlayPrimary();
            PartyCartUISfxManager.PlayStartRace();
            PartyCartUISfxManager.PlaySelect(1.07f);
            PartyCartUISfxManager.PlayBack();
            PartyCartUISfxManager.PlayToggle(true);
            PartyCartUISfxManager.PlayPurchaseSuccess();
            PartyCartUISfxManager.PlayPurchaseDenied();

            Debug.Log("UI_SFX_CHECKS Passed 9 checks (7 clips, Channel.Effects bus, ignoreListenerPause=true).");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogError("UI_SFX_CHECKS Failed: " + ex);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
        finally
        {
            AudioListener.pause = originalPause;
            if (originalSettings != null) PartyCartGameSettings.Apply(originalSettings, false);
            if (managerGo != null) UnityEngine.Object.DestroyImmediate(managerGo);
        }
    }

    private static void AssertClip(AudioClip clip, string expectedName)
    {
        if (clip == null || clip.name != expectedName)
            throw new InvalidOperationException("Expected UI SFX clip " + expectedName + ", got " + (clip != null ? clip.name : "null"));
    }
}
