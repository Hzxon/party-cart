using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Edit-mode and Play-mode diagnostic checks for the Party Cart P0 + P1 VFX polish.
/// </summary>
public static class PartyCartVfxChecks
{
    [MenuItem("Party Cart/Diagnostics/Check VFX Polish")]
    public static void RunMenu()
    {
        var failures = new List<string>();
        int passed = 0;
        RunEditModeChecks((label, ok) =>
        {
            if (ok) passed++;
            else failures.Add(label);
        });

        if (failures.Count == 0)
        {
            Debug.Log($"[Party Cart] Check VFX Polish PASSED ({passed}/{passed} checks).");
        }
        else
        {
            Debug.LogError($"[Party Cart] Check VFX Polish FAILED ({failures.Count} failed): " + string.Join("; ", failures));
        }
    }

    public static void RunEditModeChecks(Action<string, bool> check)
    {
        string[] vfxResources =
        {
            "PartyCart/VFX/CFXR_Bomb_Explosion_Main",
            "PartyCart/VFX/CFXR_Bomb_Explosion_Core",
            "PartyCart/VFX/CFXR_Bomb_BoomText",
            "PartyCart/VFX/CFXR_ItemBox_Poof",
            "PartyCart/VFX/CFXR_ItemBox_Aura",
            "PartyCart/VFX/CFXR_Shield_Impact",
            "PartyCart/VFX/CFXR_Shield_Flash"
        };

        for (int i = 0; i < vfxResources.Length; i++)
        {
            var prefab = Resources.Load<GameObject>(vfxResources[i]);
            check($"VFX resource {vfxResources[i]} is accessible", prefab != null);
        }

        var fireTrail = Resources.Load<GameObject>("PartyCart/VFX_Trail_Fire");
        check("VFX_Trail_Fire prefab loads cleanly", fireTrail != null);
        if (fireTrail != null)
        {
            var trails = fireTrail.GetComponentsInChildren<TrailRenderer>(true);
            check("VFX_Trail_Fire contains 3 TrailRenderers", trails.Length == 3);
            for (int i = 0; i < trails.Length; i++)
            {
                var tr = trails[i];
                var curve = tr.widthCurve;
                bool tapered = curve != null && curve.keys != null && curve.keys.Length >= 2 && curve.keys[curve.keys.Length - 1].value < 0.1f;
                check($"VFX_Trail_Fire '{tr.name}' is proportional, subdivided, and tapered",
                    tr.numCornerVertices >= 4 && tr.widthMultiplier < 1.0f && tapered);
            }
        }

        var boomClip = PartyCartBombAudio.ResolveClip();
        check("Bomb explosion SFX resolves a valid AudioClip", boomClip != null && boomClip.length > 0.3f);
    }

    public static void RunPlayModeChecks(Action<string, bool> check)
    {
        RunEditModeChecks(check);

        // Verify Bob-omb Option B components & detonation
        var proj = PartyCartBobOmbProjectile.Throw(null, new Vector3(9200f, 30f, 9200f), Quaternion.identity, Vector3.forward * 10f);
        check("Thrown Bob-omb builds telegraph ring, fuse sparks, and drop shadow",
            proj != null && proj.HasTelegraphRing && proj.HasFuseSparks && proj.HasDropShadow);

        if (proj != null)
        {
            proj.Detonate();
            var blastVfx = GameObject.Find("BobOmb Explosion VFX");
            check("Bob-omb detonation spawns layered BobOmb Explosion VFX", blastVfx != null);
            if (blastVfx != null) UnityEngine.Object.Destroy(blastVfx);
            var sfx = GameObject.Find("BobOmb Explosion SFX");
            if (sfx != null) UnityEngine.Object.Destroy(sfx);
        }

        // Verify AI Kart VFX parity on all CarControllers in SampleScene
        var aiCars = UnityEngine.Object.FindObjectsByType<CarController>(FindObjectsInactive.Exclude);
        bool allAiHaveVfx = aiCars.Length > 0;
        for (int i = 0; i < aiCars.Length; i++)
        {
            if (aiCars[i] == null || aiCars[i].GetComponent<PartyCartAIKartVfx>() == null)
            {
                allAiHaveVfx = false;
                break;
            }
        }
        check("All AI CarControllers in SampleScene have PartyCartAIKartVfx attached", allAiHaveVfx);

        // Verify Player drift sparks & skidmarks configuration
        var playerDriver = UnityEngine.Object.FindAnyObjectByType<FungsiGerak>();
        if (playerDriver != null)
        {
            var driftFx = playerDriver.GetComponent<PartyCartDriftEffects>();
            var juice = playerDriver.GetComponent<PartyCartKartVisualJuice>();
            check("Player kart has PartyCartDriftEffects and PartyCartKartVisualJuice", driftFx != null && juice != null);
            if (juice != null)
            {
                var trails = juice.GetComponentsInChildren<TrailRenderer>(true);
                bool hasGroundSkid = false;
                for (int i = 0; i < trails.Length; i++)
                {
                    if (trails[i].alignment == LineAlignment.TransformZ && trails[i].numCornerVertices >= 4)
                    {
                        hasGroundSkid = true;
                        break;
                    }
                }
                check("Player skidmark trails use ground-aligned TransformZ and smooth corners", hasGroundSkid);
            }
        }

        // Verify ItemBox aura attachment
        var itemBox = UnityEngine.Object.FindAnyObjectByType<PartyCartItemBox>();
        check("Item boxes include CFXR_ItemBox_Aura under ItemBoxVisualPivot",
            itemBox != null && itemBox.transform.Find("ItemBoxVisualPivot/CFXR_ItemBox_Aura") != null);
    }
}
