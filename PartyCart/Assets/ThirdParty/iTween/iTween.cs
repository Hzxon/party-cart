// Copyright (c) 2009-2011 Bob Berkebile (Pixelplacement) — Unity 6 compatibility update (removed legacy GUIText/GUITexture references).
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class iTween : MonoBehaviour
{
    public static List<Hashtable> tweens = new List<Hashtable>();
    private static GameObject cameraFade;

    public string id;
    public string type;
    public string method;
    public EaseType easeType;
    public float time;
    public float delay;
    public LoopType loopType;
    public bool isRunning;
    public bool isPaused;
    public string _name;

    private float runningTime;
    private float percentage;
    private float delayStarted;
    private bool kinematic;
    private bool isLocal;
    private bool loop;
    private bool reverse;
    private bool wasPaused;
    private bool physics;
    private Hashtable tweenArguments;
    private Space space;
    private delegate float EasingFunction(float start, float end, float value);
    private delegate void ApplyTween();
    private EasingFunction ease;
    private ApplyTween apply;
    private Vector3[] vector3s;
    private Vector2[] vector2s;
    private Color[,] colors;
    private float[] floats;
    private Rect[] rects;
    private Vector3 preUpdate;
    private Vector3 postUpdate;
    private float lastRealTime;
    private bool useRealTime;
    private Transform thisTransform;

    public enum EaseType
    {
        easeInQuad,
        easeOutQuad,
        easeInOutQuad,
        easeInCubic,
        easeOutCubic,
        easeInOutCubic,
        easeInQuart,
        easeOutQuart,
        easeInOutQuart,
        easeInQuint,
        easeOutQuint,
        easeInOutQuint,
        easeInSine,
        easeOutSine,
        easeInOutSine,
        easeInExpo,
        easeOutExpo,
        easeInOutExpo,
        easeInCirc,
        easeOutCirc,
        easeInOutCirc,
        linear,
        spring,
        easeInBounce,
        easeOutBounce,
        easeInOutBounce,
        easeInBack,
        easeOutBack,
        easeInOutBack,
        easeInElastic,
        easeOutElastic,
        easeInOutElastic,
        punch
    }

    public enum LoopType
    {
        none,
        loop,
        pingPong
    }

    public enum NamedValueColor
    {
        _Color,
        _SpecColor,
        _Emission,
        _ReflectColor
    }

    public static void Init(GameObject target)
    {
        MoveBy(target, Vector3.zero, 0f);
    }

    public static void ValueTo(GameObject target, Hashtable args)
    {
        args = CleanArgs(args);
        if (!args.Contains("onupdate") || !args.Contains("from") || !args.Contains("to"))
        {
            Debug.LogError("iTween Error: ValueTo() requires an 'onupdate' callback function and a 'from' and 'to' property. Supplied: " + args);
            return;
        }
        args["type"] = "value";
        if (args["from"].GetType() == typeof(Vector2)) args["method"] = "vector2";
        else if (args["from"].GetType() == typeof(Vector3)) args["method"] = "vector3";
        else if (args["from"].GetType() == typeof(Rect)) args["method"] = "rect";
        else if (args["from"].GetType() == typeof(float)) args["method"] = "float";
        else if (args["from"].GetType() == typeof(Color)) args["method"] = "color";
        else
        {
            Debug.LogError("iTween Error: ValueTo() only works with interpolating Vector3s, Vector2s, floats, ints, Rects and Colors!");
            return;
        }
        if (!args.Contains("easetype")) args.Add("easetype", EaseType.linear);
        Launch(target, args);
    }

    public static void FadeFrom(GameObject target, float alpha, float time)
    {
        FadeFrom(target, Hash("alpha", alpha, "time", time));
    }

    public static void FadeFrom(GameObject target, Hashtable args)
    {
        ColorFrom(target, args);
    }

    public static void FadeTo(GameObject target, float alpha, float time)
    {
        FadeTo(target, Hash("alpha", alpha, "time", time));
    }

    public static void FadeTo(GameObject target, Hashtable args)
    {
        ColorTo(target, args);
    }

    public static void ColorFrom(GameObject target, Color color, float time)
    {
        ColorFrom(target, Hash("color", color, "time", time));
    }

    public static void ColorFrom(GameObject target, Hashtable args)
    {
        Color color = new Color();
        Color original = new Color();
        args = CleanArgs(args);
        if (!args.Contains("includechildren") || (bool)args["includechildren"])
        {
            foreach (Transform child in target.transform)
            {
                Hashtable childArgs = (Hashtable)args.Clone();
                childArgs["ischild"] = true;
                ColorFrom(child.gameObject, childArgs);
            }
        }
        if (!args.Contains("easetype")) args.Add("easetype", EaseType.linear);

        var renderer = target.GetComponent<Renderer>();
        if (renderer != null && renderer.material != null)
        {
            original = color = renderer.material.color;
        }

        if (args.Contains("color")) color = (Color)args["color"];
        else
        {
            if (args.Contains("r")) color.r = (float)args["r"];
            if (args.Contains("g")) color.g = (float)args["g"];
            if (args.Contains("b")) color.b = (float)args["b"];
            if (args.Contains("a")) color.a = (float)args["a"];
        }
        if (args.Contains("amount"))
        {
            color.a = (float)args["amount"];
            args.Remove("amount");
        }
        else if (args.Contains("alpha"))
        {
            color.a = (float)args["alpha"];
            args.Remove("alpha");
        }

        if (renderer != null && renderer.material != null) renderer.material.color = color;
        args["color"] = original;
        args["type"] = "color";
        args["method"] = "to";
        Launch(target, args);
    }

    public static void ColorTo(GameObject target, Color color, float time)
    {
        ColorTo(target, Hash("color", color, "time", time));
    }

    public static void ColorTo(GameObject target, Hashtable args)
    {
        args = CleanArgs(args);
        if (!args.Contains("includechildren") || (bool)args["includechildren"])
        {
            foreach (Transform child in target.transform)
            {
                Hashtable childArgs = (Hashtable)args.Clone();
                childArgs["ischild"] = true;
                ColorTo(child.gameObject, childArgs);
            }
        }
        if (!args.Contains("easetype")) args.Add("easetype", EaseType.linear);
        args["type"] = "color";
        args["method"] = "to";
        Launch(target, args);
    }

    public static void MoveTo(GameObject target, Vector3 position, float time)
    {
        MoveTo(target, Hash("position", position, "time", time));
    }

    public static void MoveTo(GameObject target, Hashtable args)
    {
        args = CleanArgs(args);
        if (args.Contains("position") && args["position"].GetType() == typeof(Transform))
        {
            Transform trans = (Transform)args["position"];
            args["position"] = trans.position;
            args["rotation"] = trans.rotation;
            args["scale"] = trans.localScale;
        }
        args["type"] = "move";
        args["method"] = "to";
        Launch(target, args);
    }

    public static void MoveFrom(GameObject target, Vector3 position, float time)
    {
        MoveFrom(target, Hash("position", position, "time", time));
    }

    public static void MoveFrom(GameObject target, Hashtable args)
    {
        args = CleanArgs(args);
        bool tempIsLocal = args.Contains("islocal") ? (bool)args["islocal"] : false;
        Vector3 tempPos = tempIsLocal ? target.transform.localPosition : target.transform.position;
        Vector3 startPos = tempPos;
        if (args.Contains("position"))
        {
            if (args["position"].GetType() == typeof(Transform)) startPos = ((Transform)args["position"]).position;
            else if (args["position"].GetType() == typeof(Vector3)) startPos = (Vector3)args["position"];
        }
        else
        {
            if (args.Contains("x")) startPos.x = (float)args["x"];
            if (args.Contains("y")) startPos.y = (float)args["y"];
            if (args.Contains("z")) startPos.z = (float)args["z"];
        }
        if (tempIsLocal) target.transform.localPosition = startPos;
        else target.transform.position = startPos;

        args["position"] = tempPos;
        args["type"] = "move";
        args["method"] = "to";
        Launch(target, args);
    }

    public static void MoveBy(GameObject target, Vector3 amount, float time)
    {
        MoveBy(target, Hash("amount", amount, "time", time));
    }

    public static void MoveBy(GameObject target, Hashtable args)
    {
        args = CleanArgs(args);
        args["type"] = "move";
        args["method"] = "by";
        Launch(target, args);
    }

    public static void ScaleTo(GameObject target, Vector3 scale, float time)
    {
        ScaleTo(target, Hash("scale", scale, "time", time));
    }

    public static void ScaleTo(GameObject target, Hashtable args)
    {
        args = CleanArgs(args);
        if (args.Contains("scale") && args["scale"].GetType() == typeof(Transform))
        {
            Transform trans = (Transform)args["scale"];
            args["position"] = trans.position;
            args["rotation"] = trans.rotation;
            args["scale"] = trans.localScale;
        }
        args["type"] = "scale";
        args["method"] = "to";
        Launch(target, args);
    }

    public static void ScaleFrom(GameObject target, Vector3 scale, float time)
    {
        ScaleFrom(target, Hash("scale", scale, "time", time));
    }

    public static void ScaleFrom(GameObject target, Hashtable args)
    {
        args = CleanArgs(args);
        Vector3 tempScale = target.transform.localScale;
        Vector3 startScale = tempScale;
        if (args.Contains("scale"))
        {
            if (args["scale"].GetType() == typeof(Transform)) startScale = ((Transform)args["scale"]).localScale;
            else if (args["scale"].GetType() == typeof(Vector3)) startScale = (Vector3)args["scale"];
        }
        else
        {
            if (args.Contains("x")) startScale.x = (float)args["x"];
            if (args.Contains("y")) startScale.y = (float)args["y"];
            if (args.Contains("z")) startScale.z = (float)args["z"];
        }
        target.transform.localScale = startScale;
        args["scale"] = tempScale;
        args["type"] = "scale";
        args["method"] = "to";
        Launch(target, args);
    }

    public static void RotateTo(GameObject target, Vector3 rotation, float time)
    {
        RotateTo(target, Hash("rotation", rotation, "time", time));
    }

    public static void RotateTo(GameObject target, Hashtable args)
    {
        args = CleanArgs(args);
        args["type"] = "rotate";
        args["method"] = "to";
        Launch(target, args);
    }

    public static void PunchScale(GameObject target, Vector3 amount, float time)
    {
        PunchScale(target, Hash("amount", amount, "time", time));
    }

    public static void PunchScale(GameObject target, Hashtable args)
    {
        args = CleanArgs(args);
        args["type"] = "punch";
        args["method"] = "scale";
        args["easetype"] = EaseType.punch;
        Launch(target, args);
    }

    private void GenerateTargets()
    {
        switch (type)
        {
            case "value":
                switch (method)
                {
                    case "float": GenerateFloatTargets(); apply = new ApplyTween(ApplyFloatTargets); break;
                    case "vector2": GenerateVector2Targets(); apply = new ApplyTween(ApplyVector2Targets); break;
                    case "vector3": GenerateVector3Targets(); apply = new ApplyTween(ApplyVector3Targets); break;
                    case "color": GenerateColorTargets(); apply = new ApplyTween(ApplyColorTargets); break;
                    case "rect": GenerateRectTargets(); apply = new ApplyTween(ApplyRectTargets); break;
                }
                break;
            case "color":
                GenerateColorToTargets();
                apply = new ApplyTween(ApplyColorToTargets);
                break;
            case "move":
                switch (method)
                {
                    case "to": GenerateMoveToTargets(); apply = new ApplyTween(ApplyMoveToTargets); break;
                    case "by": GenerateMoveByTargets(); apply = new ApplyTween(ApplyMoveByTargets); break;
                }
                break;
            case "scale":
                GenerateScaleToTargets();
                apply = new ApplyTween(ApplyScaleToTargets);
                break;
            case "rotate":
                GenerateRotateToTargets();
                apply = new ApplyTween(ApplyRotateToTargets);
                break;
            case "punch":
                GeneratePunchScaleTargets();
                apply = new ApplyTween(ApplyPunchScaleTargets);
                break;
        }
    }

    private void GenerateRectTargets()
    {
        rects = new Rect[3];
        rects[0] = (Rect)tweenArguments["from"];
        rects[1] = (Rect)tweenArguments["to"];
    }

    private void GenerateColorTargets()
    {
        colors = new Color[1, 3];
        colors[0, 0] = (Color)tweenArguments["from"];
        colors[0, 1] = (Color)tweenArguments["to"];
    }

    private void GenerateVector3Targets()
    {
        vector3s = new Vector3[3];
        vector3s[0] = (Vector3)tweenArguments["from"];
        vector3s[1] = (Vector3)tweenArguments["to"];
        if (tweenArguments.Contains("speed"))
        {
            float distance = Math.Abs(Vector3.Distance(vector3s[0], vector3s[1]));
            time = distance / (float)tweenArguments["speed"];
        }
    }

    private void GenerateVector2Targets()
    {
        vector2s = new Vector2[3];
        vector2s[0] = (Vector2)tweenArguments["from"];
        vector2s[1] = (Vector2)tweenArguments["to"];
        if (tweenArguments.Contains("speed"))
        {
            Vector3 fromV3 = new Vector3(vector2s[0].x, vector2s[0].y, 0);
            Vector3 toV3 = new Vector3(vector2s[1].x, vector2s[1].y, 0);
            float distance = Math.Abs(Vector3.Distance(fromV3, toV3));
            time = distance / (float)tweenArguments["speed"];
        }
    }

    private void GenerateFloatTargets()
    {
        floats = new float[3];
        floats[0] = (float)tweenArguments["from"];
        floats[1] = (float)tweenArguments["to"];
        if (tweenArguments.Contains("speed"))
        {
            float distance = Math.Abs(floats[0] - floats[1]);
            time = distance / (float)tweenArguments["speed"];
        }
    }

    private void GenerateColorToTargets()
    {
        var r = GetComponent<Renderer>();
        if (r != null && r.materials != null)
        {
            colors = new Color[r.materials.Length, 3];
            for (int i = 0; i < r.materials.Length; i++)
            {
                colors[i, 0] = r.materials[i].GetColor(tweenArguments["namedcolorvalue"].ToString());
                colors[i, 1] = colors[i, 0];
            }
            if (tweenArguments.Contains("color"))
            {
                for (int i = 0; i < r.materials.Length; i++) colors[i, 1] = (Color)tweenArguments["color"];
            }
            else
            {
                for (int i = 0; i < r.materials.Length; i++)
                {
                    if (tweenArguments.Contains("r")) colors[i, 1].r = (float)tweenArguments["r"];
                    if (tweenArguments.Contains("g")) colors[i, 1].g = (float)tweenArguments["g"];
                    if (tweenArguments.Contains("b")) colors[i, 1].b = (float)tweenArguments["b"];
                    if (tweenArguments.Contains("a")) colors[i, 1].a = (float)tweenArguments["a"];
                }
            }
        }
        else
        {
            colors = new Color[1, 3];
        }
    }

    private void GenerateMoveToTargets()
    {
        vector3s = new Vector3[3];
        vector3s[0] = isLocal ? thisTransform.localPosition : thisTransform.position;
        vector3s[1] = vector3s[0];
        if (tweenArguments.Contains("position"))
        {
            if (tweenArguments["position"].GetType() == typeof(Transform)) vector3s[1] = ((Transform)tweenArguments["position"]).position;
            else if (tweenArguments["position"].GetType() == typeof(Vector3)) vector3s[1] = (Vector3)tweenArguments["position"];
        }
        else
        {
            if (tweenArguments.Contains("x")) vector3s[1].x = (float)tweenArguments["x"];
            if (tweenArguments.Contains("y")) vector3s[1].y = (float)tweenArguments["y"];
            if (tweenArguments.Contains("z")) vector3s[1].z = (float)tweenArguments["z"];
        }
        if (tweenArguments.Contains("speed"))
        {
            float distance = Math.Abs(Vector3.Distance(vector3s[0], vector3s[1]));
            time = distance / (float)tweenArguments["speed"];
        }
    }

    private void GenerateMoveByTargets()
    {
        vector3s = new Vector3[6];
        vector3s[4] = thisTransform.eulerAngles;
        vector3s[0] = vector3s[1] = vector3s[3] = thisTransform.position;
        if (tweenArguments.Contains("amount")) vector3s[1] = vector3s[0] + (Vector3)tweenArguments["amount"];
        else
        {
            if (tweenArguments.Contains("x")) vector3s[1].x = vector3s[0].x + (float)tweenArguments["x"];
            if (tweenArguments.Contains("y")) vector3s[1].y = vector3s[0].y + (float)tweenArguments["y"];
            if (tweenArguments.Contains("z")) vector3s[1].z = vector3s[0].z + (float)tweenArguments["z"];
        }
        thisTransform.Translate(vector3s[1] - vector3s[0], space);
        vector3s[5] = thisTransform.position;
        thisTransform.position = vector3s[0];
        vector3s[1] = vector3s[5];
    }

    private void GenerateScaleToTargets()
    {
        vector3s = new Vector3[3];
        vector3s[0] = vector3s[1] = thisTransform.localScale;
        if (tweenArguments.Contains("scale"))
        {
            if (tweenArguments["scale"].GetType() == typeof(Transform)) vector3s[1] = ((Transform)tweenArguments["scale"]).localScale;
            else if (tweenArguments["scale"].GetType() == typeof(Vector3)) vector3s[1] = (Vector3)tweenArguments["scale"];
        }
        else
        {
            if (tweenArguments.Contains("x")) vector3s[1].x = (float)tweenArguments["x"];
            if (tweenArguments.Contains("y")) vector3s[1].y = (float)tweenArguments["y"];
            if (tweenArguments.Contains("z")) vector3s[1].z = (float)tweenArguments["z"];
        }
    }

    private void GenerateRotateToTargets()
    {
        vector3s = new Vector3[3];
        vector3s[0] = isLocal ? thisTransform.localEulerAngles : thisTransform.eulerAngles;
        vector3s[1] = vector3s[0];
        if (tweenArguments.Contains("rotation"))
        {
            if (tweenArguments["rotation"].GetType() == typeof(Transform)) vector3s[1] = ((Transform)tweenArguments["rotation"]).eulerAngles;
            else if (tweenArguments["rotation"].GetType() == typeof(Vector3)) vector3s[1] = (Vector3)tweenArguments["rotation"];
        }
        else
        {
            if (tweenArguments.Contains("x")) vector3s[1].x = (float)tweenArguments["x"];
            if (tweenArguments.Contains("y")) vector3s[1].y = (float)tweenArguments["y"];
            if (tweenArguments.Contains("z")) vector3s[1].z = (float)tweenArguments["z"];
        }
        vector3s[1] = new Vector3(
            clerp(vector3s[0].x, vector3s[1].x, 1),
            clerp(vector3s[0].y, vector3s[1].y, 1),
            clerp(vector3s[0].z, vector3s[1].z, 1));
    }

    private void GeneratePunchScaleTargets()
    {
        vector3s = new Vector3[4];
        vector3s[0] = thisTransform.localScale;
        vector3s[1] = Vector3.zero;
        if (tweenArguments.Contains("amount")) vector3s[1] = (Vector3)tweenArguments["amount"];
        else
        {
            if (tweenArguments.Contains("x")) vector3s[1].x = (float)tweenArguments["x"];
            if (tweenArguments.Contains("y")) vector3s[1].y = (float)tweenArguments["y"];
            if (tweenArguments.Contains("z")) vector3s[1].z = (float)tweenArguments["z"];
        }
    }

    private void ApplyRectTargets()
    {
        rects[2].x = ease(rects[0].x, rects[1].x, percentage);
        rects[2].y = ease(rects[0].y, rects[1].y, percentage);
        rects[2].width = ease(rects[0].width, rects[1].width, percentage);
        rects[2].height = ease(rects[0].height, rects[1].height, percentage);
        tweenArguments["onupdateparams"] = rects[2];
    }

    private void ApplyColorTargets()
    {
        colors[0, 2].r = ease(colors[0, 0].r, colors[0, 1].r, percentage);
        colors[0, 2].g = ease(colors[0, 0].g, colors[0, 1].g, percentage);
        colors[0, 2].b = ease(colors[0, 0].b, colors[0, 1].b, percentage);
        colors[0, 2].a = ease(colors[0, 0].a, colors[0, 1].a, percentage);
        tweenArguments["onupdateparams"] = colors[0, 2];
    }

    private void ApplyVector3Targets()
    {
        vector3s[2].x = ease(vector3s[0].x, vector3s[1].x, percentage);
        vector3s[2].y = ease(vector3s[0].y, vector3s[1].y, percentage);
        vector3s[2].z = ease(vector3s[0].z, vector3s[1].z, percentage);
        tweenArguments["onupdateparams"] = vector3s[2];
    }

    private void ApplyVector2Targets()
    {
        vector2s[2].x = ease(vector2s[0].x, vector2s[1].x, percentage);
        vector2s[2].y = ease(vector2s[0].y, vector2s[1].y, percentage);
        tweenArguments["onupdateparams"] = vector2s[2];
    }

    private void ApplyFloatTargets()
    {
        floats[2] = ease(floats[0], floats[1], percentage);
        tweenArguments["onupdateparams"] = floats[2];
    }

    private void ApplyColorToTargets()
    {
        var r = GetComponent<Renderer>();
        if (r == null || r.materials == null) return;
        for (int i = 0; i < r.materials.Length; i++)
        {
            colors[i, 2].r = ease(colors[i, 0].r, colors[i, 1].r, percentage);
            colors[i, 2].g = ease(colors[i, 0].g, colors[i, 1].g, percentage);
            colors[i, 2].b = ease(colors[i, 0].b, colors[i, 1].b, percentage);
            colors[i, 2].a = ease(colors[i, 0].a, colors[i, 1].a, percentage);
            r.materials[i].SetColor(tweenArguments["namedcolorvalue"].ToString(), colors[i, 2]);
        }
    }

    private void ApplyMoveToTargets()
    {
        preUpdate = thisTransform.position;
        vector3s[2].x = ease(vector3s[0].x, vector3s[1].x, percentage);
        vector3s[2].y = ease(vector3s[0].y, vector3s[1].y, percentage);
        vector3s[2].z = ease(vector3s[0].z, vector3s[1].z, percentage);
        if (isLocal) thisTransform.localPosition = vector3s[2];
        else thisTransform.position = vector3s[2];
        if (percentage == 1f)
        {
            if (isLocal) thisTransform.localPosition = vector3s[1];
            else thisTransform.position = vector3s[1];
        }
        postUpdate = thisTransform.position;
        if (physics)
        {
            thisTransform.position = preUpdate;
            var rb = GetComponent<Rigidbody>();
            if (rb != null) rb.MovePosition(postUpdate);
        }
    }

    private void ApplyMoveByTargets()
    {
        vector3s[2].x = ease(vector3s[0].x, vector3s[1].x, percentage);
        vector3s[2].y = ease(vector3s[0].y, vector3s[1].y, percentage);
        vector3s[2].z = ease(vector3s[0].z, vector3s[1].z, percentage);
        thisTransform.position = vector3s[2];
        if (percentage == 1f) thisTransform.position = vector3s[1];
    }

    private void ApplyScaleToTargets()
    {
        vector3s[2].x = ease(vector3s[0].x, vector3s[1].x, percentage);
        vector3s[2].y = ease(vector3s[0].y, vector3s[1].y, percentage);
        vector3s[2].z = ease(vector3s[0].z, vector3s[1].z, percentage);
        thisTransform.localScale = vector3s[2];
        if (percentage == 1f) thisTransform.localScale = vector3s[1];
    }

    private void ApplyRotateToTargets()
    {
        vector3s[2].x = ease(vector3s[0].x, vector3s[1].x, percentage);
        vector3s[2].y = ease(vector3s[0].y, vector3s[1].y, percentage);
        vector3s[2].z = ease(vector3s[0].z, vector3s[1].z, percentage);
        if (isLocal) thisTransform.localEulerAngles = vector3s[2];
        else thisTransform.eulerAngles = vector3s[2];
        if (percentage == 1f)
        {
            if (isLocal) thisTransform.localEulerAngles = vector3s[1];
            else thisTransform.eulerAngles = vector3s[1];
        }
    }

    private void ApplyPunchScaleTargets()
    {
        vector3s[2].x = punch(vector3s[1].x, percentage);
        vector3s[2].y = punch(vector3s[1].y, percentage);
        vector3s[2].z = punch(vector3s[1].z, percentage);
        thisTransform.localScale = vector3s[0] + vector3s[2];
        if (percentage == 1f) thisTransform.localScale = vector3s[0];
    }

    private IEnumerator TweenDelay()
    {
        delayStarted = Time.time;
        yield return new WaitForSeconds(delay);
        if (wasPaused)
        {
            wasPaused = false;
            TweenStart();
        }
    }

    private void TweenStart()
    {
        CallBack("onstart");
        if (!loop) ConflictCheck();
        GenerateTargets();
        isRunning = true;
    }

    private IEnumerator TweenRestart()
    {
        if (delay > 0f)
        {
            delayStarted = Time.time;
            yield return new WaitForSeconds(delay);
        }
        loop = true;
        TweenStart();
    }

    private void TweenUpdate()
    {
        apply();
        CallBack("onupdate");
        UpdatePercentage();
    }

    private void TweenComplete()
    {
        isRunning = false;
        percentage = percentage > 0.5f ? 1f : 0f;
        apply();
        if (type == "value") CallBack("onupdate");
        if (loopType == LoopType.none) Dispose();
        else TweenLoop();
        CallBack("oncomplete");
    }

    private void TweenLoop()
    {
        switch (loopType)
        {
            case LoopType.loop:
                percentage = 0f;
                runningTime = 0f;
                apply();
                StartCoroutine(TweenRestart());
                break;
            case LoopType.pingPong:
                reverse = !reverse;
                runningTime = 0f;
                StartCoroutine(TweenRestart());
                break;
        }
    }

    public static Hashtable Hash(params object[] args)
    {
        Hashtable hashTable = new Hashtable(args.Length / 2);
        if (args.Length % 2 != 0)
        {
            Debug.LogError("Tween Error: Hash requires an even number of arguments!");
            return null;
        }
        int i = 0;
        while (i < args.Length - 1)
        {
            hashTable.Add(args[i], args[i + 1]);
            i += 2;
        }
        return hashTable;
    }

    public static void Stop()
    {
        for (int i = 0; i < tweens.Count; i++)
        {
            Hashtable currentTween = tweens[i];
            GameObject target = (GameObject)currentTween["target"];
            if (target != null) Stop(target);
        }
        tweens.Clear();
    }

    public static void Stop(GameObject target)
    {
        if (target == null) return;
        Component[] components = target.GetComponents(typeof(iTween));
        foreach (iTween item in components) item.Dispose();
    }

    public static void StopByName(GameObject target, string name)
    {
        if (target == null) return;
        Component[] components = target.GetComponents(typeof(iTween));
        foreach (iTween item in components)
        {
            if (item._name == name) item.Dispose();
        }
    }

    public static void StopByName(string name)
    {
        for (int i = tweens.Count - 1; i >= 0; i--)
        {
            if (i < tweens.Count && tweens[i].Contains("name") && (string)tweens[i]["name"] == name)
            {
                GameObject target = (GameObject)tweens[i]["target"];
                if (target != null) StopByName(target, name);
            }
        }
    }

    public static int Count() => tweens.Count;

    public static int Count(GameObject target)
    {
        return target == null ? 0 : target.GetComponents(typeof(iTween)).Length;
    }

    private void Awake()
    {
        thisTransform = transform;
        RetrieveArgs();
        lastRealTime = Time.realtimeSinceStartup;
    }

    private IEnumerator Start()
    {
        if (delay > 0f)
        {
            if (useRealTime)
            {
                float waitUntil = Time.realtimeSinceStartup + delay;
                while (Time.realtimeSinceStartup < waitUntil) yield return null;
            }
            else
            {
                yield return StartCoroutine(TweenDelay());
            }
        }
        TweenStart();
    }

    private void Update()
    {
        if (isRunning && !physics)
        {
            if (!reverse)
            {
                if (percentage < 1f) TweenUpdate();
                else TweenComplete();
            }
            else
            {
                if (percentage > 0f) TweenUpdate();
                else TweenComplete();
            }
        }
        if (useRealTime) lastRealTime = Time.realtimeSinceStartup;
    }

    private void FixedUpdate()
    {
        if (isRunning && physics)
        {
            if (!reverse)
            {
                if (percentage < 1f) TweenUpdate();
                else TweenComplete();
            }
            else
            {
                if (percentage > 0f) TweenUpdate();
                else TweenComplete();
            }
        }
    }

    private void LateUpdate()
    {
        if (tweenArguments != null && tweenArguments.Contains("looktarget") && isRunning)
        {
            if (type == "move" || type == "shake" || type == "punch")
            {
                LookUpdate();
            }
        }
    }

    private void LookUpdate()
    {
        if (tweenArguments["looktarget"] is Transform trans) thisTransform.LookAt(trans);
        else if (tweenArguments["looktarget"] is Vector3 pos) thisTransform.LookAt(pos);
    }

    private void OnEnable()
    {
        if (isRunning) EnableKinematic();
        if (isPaused)
        {
            isPaused = false;
            if (delay > 0f)
            {
                wasPaused = true;
                ResumeDelay();
            }
            else
            {
                isRunning = true;
            }
        }
        if (useRealTime) lastRealTime = Time.realtimeSinceStartup;
    }

    private void OnDisable()
    {
        if (isRunning) DisableKinematic();
    }

    private void RetrieveArgs()
    {
        foreach (Hashtable item in tweens)
        {
            if ((GameObject)item["target"] == gameObject)
            {
                tweenArguments = item;
                break;
            }
        }
        if (tweenArguments == null) return;

        id = (string)tweenArguments["id"];
        type = (string)tweenArguments["type"];
        method = (string)tweenArguments["method"];
        _name = tweenArguments.Contains("name") ? (string)tweenArguments["name"] : string.Empty;
        time = tweenArguments.Contains("time") ? (float)tweenArguments["time"] : 1f;
        delay = tweenArguments.Contains("delay") ? (float)tweenArguments["delay"] : 0f;
        loopType = tweenArguments.Contains("looptype") ? (LoopType)tweenArguments["looptype"] : LoopType.none;
        easeType = tweenArguments.Contains("easetype") ? (EaseType)tweenArguments["easetype"] : EaseType.easeOutExpo;
        useRealTime = tweenArguments.Contains("ignoretimescale") && (bool)tweenArguments["ignoretimescale"];
        isLocal = tweenArguments.Contains("islocal") && (bool)tweenArguments["islocal"];
        space = tweenArguments.Contains("space") ? (Space)tweenArguments["space"] : Space.Self;
        var rb = GetComponent<Rigidbody>();
        if (rb != null && tweenArguments.Contains("physics")) physics = (bool)tweenArguments["physics"];
        if (tweenArguments.Contains("namedcolorvalue"))
            tweenArguments["namedcolorvalue"] = tweenArguments["namedcolorvalue"].ToString();
        else
            tweenArguments["namedcolorvalue"] = NamedValueColor._Color.ToString();

        GetEasingFunction();
        if (time <= 0f) time = 0.0001f;
    }

    private void GetEasingFunction()
    {
        switch (easeType)
        {
            case EaseType.easeInQuad: ease = easeInQuad; break;
            case EaseType.easeOutQuad: ease = easeOutQuad; break;
            case EaseType.easeInOutQuad: ease = easeInOutQuad; break;
            case EaseType.easeInCubic: ease = easeInCubic; break;
            case EaseType.easeOutCubic: ease = easeOutCubic; break;
            case EaseType.easeInOutCubic: ease = easeInOutCubic; break;
            case EaseType.easeInQuart: ease = easeInQuart; break;
            case EaseType.easeOutQuart: ease = easeOutQuart; break;
            case EaseType.easeInOutQuart: ease = easeInOutQuart; break;
            case EaseType.easeInQuint: ease = easeInQuint; break;
            case EaseType.easeOutQuint: ease = easeOutQuint; break;
            case EaseType.easeInOutQuint: ease = easeInOutQuint; break;
            case EaseType.easeInSine: ease = easeInSine; break;
            case EaseType.easeOutSine: ease = easeOutSine; break;
            case EaseType.easeInOutSine: ease = easeInOutSine; break;
            case EaseType.easeInExpo: ease = easeInExpo; break;
            case EaseType.easeOutExpo: ease = easeOutExpo; break;
            case EaseType.easeInOutExpo: ease = easeInOutExpo; break;
            case EaseType.easeInCirc: ease = easeInCirc; break;
            case EaseType.easeOutCirc: ease = easeOutCirc; break;
            case EaseType.easeInOutCirc: ease = easeInOutCirc; break;
            case EaseType.linear: ease = linear; break;
            case EaseType.spring: ease = spring; break;
            case EaseType.easeInBounce: ease = easeInBounce; break;
            case EaseType.easeOutBounce: ease = easeOutBounce; break;
            case EaseType.easeInOutBounce: ease = easeInOutBounce; break;
            case EaseType.easeInBack: ease = easeInBack; break;
            case EaseType.easeOutBack: ease = easeOutBack; break;
            case EaseType.easeInOutBack: ease = easeInOutBack; break;
            case EaseType.easeInElastic: ease = easeInElastic; break;
            case EaseType.easeOutElastic: ease = easeOutElastic; break;
            case EaseType.easeInOutElastic: ease = easeInOutElastic; break;
            default: ease = linear; break;
        }
    }

    private void UpdatePercentage()
    {
        if (useRealTime)
        {
            float delta = Time.realtimeSinceStartup - lastRealTime;
            runningTime += reverse ? -delta : delta;
        }
        else
        {
            runningTime += reverse ? -Time.deltaTime : Time.deltaTime;
        }
        percentage = Mathf.Clamp01(runningTime / time);
    }

    private void CallBack(string callbackType)
    {
        if (tweenArguments == null || !tweenArguments.Contains(callbackType)) return;
        if (tweenArguments.Contains("ischild") && (bool)tweenArguments["ischild"]) return;

        GameObject target = tweenArguments.Contains(callbackType + "target")
            ? (GameObject)tweenArguments[callbackType + "target"]
            : gameObject;
        if (target == null) return;

        if (tweenArguments[callbackType].GetType() == typeof(string))
        {
            target.SendMessage((string)tweenArguments[callbackType], tweenArguments[callbackType + "params"], SendMessageOptions.DontRequireReceiver);
        }
    }

    private void Dispose()
    {
        for (int i = tweens.Count - 1; i >= 0; i--)
        {
            Hashtable tween = tweens[i];
            if ((string)tween["id"] == id)
            {
                tweens.RemoveAt(i);
                break;
            }
        }
        DisableKinematic();
        Destroy(this);
    }

    private void EnableKinematic()
    {
        var rb = GetComponent<Rigidbody>();
        if (rb != null && physics)
        {
            kinematic = rb.isKinematic;
            rb.isKinematic = true;
        }
    }

    private void DisableKinematic()
    {
        if (kinematic)
        {
            var rb = GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = kinematic;
        }
    }

    private void ResumeDelay()
    {
        delay -= Time.time - delayStarted;
        StartCoroutine(TweenDelay());
    }

    private void ConflictCheck()
    {
        Component[] components = GetComponents(typeof(iTween));
        foreach (iTween item in components)
        {
            if (item == this) continue;
            if (item.type == type && item.method == method && item._name == _name && type != "value")
            {
                item.Dispose();
            }
        }
    }

    private static void Launch(GameObject target, Hashtable args)
    {
        if (target == null) return;
        if (!args.Contains("id")) args["id"] = GenerateID();
        if (!args.Contains("target")) args["target"] = target;
        tweens.Insert(0, args);
        target.AddComponent<iTween>();
    }

    private static Hashtable CleanArgs(Hashtable args)
    {
        Hashtable argsCopy = new Hashtable(args.Count);
        IDictionaryEnumerator enumerator = args.GetEnumerator();
        while (enumerator.MoveNext())
        {
            argsCopy.Add(enumerator.Key, enumerator.Value);
        }
        foreach (DictionaryEntry entry in argsCopy)
        {
            if (entry.Value != null)
            {
                if (entry.Value.GetType() == typeof(int))
                {
                    int val = (int)entry.Value;
                    args[entry.Key] = (float)val;
                }
                else if (entry.Value.GetType() == typeof(double))
                {
                    double val = (double)entry.Value;
                    args[entry.Key] = (float)val;
                }
            }
        }
        return args;
    }

    private static string GenerateID() => Guid.NewGuid().ToString("N").Substring(0, 15);

    private static float linear(float start, float end, float value) => Mathf.Lerp(start, end, value);

    private static float clerp(float start, float end, float value)
    {
        float min = 0.0f;
        float max = 360.0f;
        float half = Mathf.Abs((max - min) / 2.0f);
        float retval;
        float diff;
        if ((end - start) < -half)
        {
            diff = ((max - start) + end) * value;
            retval = start + diff;
        }
        else if ((end - start) > half)
        {
            diff = -((max - end) + start) * value;
            retval = start + diff;
        }
        else retval = start + (end - start) * value;
        return retval;
    }

    private static float spring(float start, float end, float value)
    {
        value = Mathf.Clamp01(value);
        value = (Mathf.Sin(value * Mathf.PI * (0.2f + 2.5f * value * value * value)) * Mathf.Pow(1f - value, 2.2f) + value) * (1f + (1.2f * (1f - value)));
        return start + (end - start) * value;
    }

    private static float easeInQuad(float start, float end, float value) { end -= start; return end * value * value + start; }
    private static float easeOutQuad(float start, float end, float value) { end -= start; return -end * value * (value - 2) + start; }
    private static float easeInOutQuad(float start, float end, float value)
    {
        value /= 0.5f; end -= start;
        if (value < 1) return end / 2 * value * value + start;
        value--; return -end / 2 * (value * (value - 2) - 1) + start;
    }
    private static float easeInCubic(float start, float end, float value) { end -= start; return end * value * value * value + start; }
    private static float easeOutCubic(float start, float end, float value) { value--; end -= start; return end * (value * value * value + 1) + start; }
    private static float easeInOutCubic(float start, float end, float value)
    {
        value /= 0.5f; end -= start;
        if (value < 1) return end / 2 * value * value * value + start;
        value -= 2; return end / 2 * (value * value * value + 2) + start;
    }
    private static float easeInQuart(float start, float end, float value) { end -= start; return end * value * value * value * value + start; }
    private static float easeOutQuart(float start, float end, float value) { value--; end -= start; return -end * (value * value * value * value - 1) + start; }
    private static float easeInOutQuart(float start, float end, float value)
    {
        value /= 0.5f; end -= start;
        if (value < 1) return end / 2 * value * value * value * value + start;
        value -= 2; return -end / 2 * (value * value * value * value - 2) + start;
    }
    private static float easeInQuint(float start, float end, float value) { end -= start; return end * value * value * value * value * value + start; }
    private static float easeOutQuint(float start, float end, float value) { value--; end -= start; return end * (value * value * value * value * value + 1) + start; }
    private static float easeInOutQuint(float start, float end, float value)
    {
        value /= 0.5f; end -= start;
        if (value < 1) return end / 2 * value * value * value * value * value + start;
        value -= 2; return end / 2 * (value * value * value * value * value + 2) + start;
    }
    private static float easeInSine(float start, float end, float value) { end -= start; return -end * Mathf.Cos(value / 1 * (Mathf.PI / 2)) + end + start; }
    private static float easeOutSine(float start, float end, float value) { end -= start; return end * Mathf.Sin(value / 1 * (Mathf.PI / 2)) + start; }
    private static float easeInOutSine(float start, float end, float value) { end -= start; return -end / 2 * (Mathf.Cos(Mathf.PI * value / 1) - 1) + start; }
    private static float easeInExpo(float start, float end, float value) { end -= start; return end * Mathf.Pow(2, 10 * (value / 1 - 1)) + start; }
    private static float easeOutExpo(float start, float end, float value) { end -= start; return end * (-Mathf.Pow(2, -10 * value / 1) + 1) + start; }
    private static float easeInOutExpo(float start, float end, float value)
    {
        value /= 0.5f; end -= start;
        if (value < 1) return end / 2 * Mathf.Pow(2, 10 * (value - 1)) + start;
        value--; return end / 2 * (-Mathf.Pow(2, -10 * value) + 2) + start;
    }
    private static float easeInCirc(float start, float end, float value) { end -= start; return -end * (Mathf.Sqrt(1 - value * value) - 1) + start; }
    private static float easeOutCirc(float start, float end, float value) { value--; end -= start; return end * Mathf.Sqrt(1 - value * value) + start; }
    private static float easeInOutCirc(float start, float end, float value)
    {
        value /= 0.5f; end -= start;
        if (value < 1) return -end / 2 * (Mathf.Sqrt(1 - value * value) - 1) + start;
        value -= 2; return end / 2 * (Mathf.Sqrt(1 - value * value) + 1) + start;
    }
    private static float easeInBounce(float start, float end, float value) { end -= start; float d = 1f; return end - easeOutBounce(0, end, d - value) + start; }
    private static float easeOutBounce(float start, float end, float value)
    {
        value /= 1f; end -= start;
        if (value < (1 / 2.75f)) return end * (7.5625f * value * value) + start;
        if (value < (2 / 2.75f)) { value -= (1.5f / 2.75f); return end * (7.5625f * value * value + 0.75f) + start; }
        if (value < (2.5 / 2.75)) { value -= (2.25f / 2.75f); return end * (7.5625f * value * value + 0.9375f) + start; }
        value -= (2.625f / 2.75f); return end * (7.5625f * value * value + 0.984375f) + start;
    }
    private static float easeInOutBounce(float start, float end, float value)
    {
        end -= start; float d = 1f;
        if (value < d / 2) return easeInBounce(0, end, value * 2) * 0.5f + start;
        return easeOutBounce(0, end, value * 2 - d) * 0.5f + end * 0.5f + start;
    }
    private static float easeInBack(float start, float end, float value)
    {
        end -= start; value /= 1; float s = 1.70158f;
        return end * value * value * ((s + 1) * value - s) + start;
    }
    private static float easeOutBack(float start, float end, float value)
    {
        float s = 1.70158f; end -= start; value = (value / 1) - 1;
        return end * (value * value * ((s + 1) * value + s) + 1) + start;
    }
    private static float easeInOutBack(float start, float end, float value)
    {
        float s = 1.70158f; end -= start; value /= 0.5f;
        if (value < 1) { s *= 1.525f; return end / 2 * (value * value * ((s + 1) * value - s)) + start; }
        value -= 2; s *= 1.525f; return end / 2 * (value * value * ((s + 1) * value + s) + 2) + start;
    }
    private static float easeInElastic(float start, float end, float value)
    {
        end -= start; float d = 1f; float p = d * 0.3f; float s; float a = 0;
        if (value == 0) return start;
        if ((value /= d) == 1) return start + end;
        if (a == 0f || a < Mathf.Abs(end)) { a = end; s = p / 4; }
        else s = p / (2 * Mathf.PI) * Mathf.Asin(end / a);
        return -(a * Mathf.Pow(2, 10 * (value -= 1)) * Mathf.Sin((value * d - s) * (2 * Mathf.PI) / p)) + start;
    }
    private static float easeOutElastic(float start, float end, float value)
    {
        end -= start; float d = 1f; float p = d * 0.3f; float s; float a = 0;
        if (value == 0) return start;
        if ((value /= d) == 1) return start + end;
        if (a == 0f || a < Mathf.Abs(end)) { a = end; s = p / 4; }
        else s = p / (2 * Mathf.PI) * Mathf.Asin(end / a);
        return (a * Mathf.Pow(2, -10 * value) * Mathf.Sin((value * d - s) * (2 * Mathf.PI) / p) + end + start);
    }
    private static float easeInOutElastic(float start, float end, float value)
    {
        end -= start; float d = 1f; float p = d * 0.3f; float s; float a = 0;
        if (value == 0) return start;
        if ((value /= d / 2) == 2) return start + end;
        if (a == 0f || a < Mathf.Abs(end)) { a = end; s = p / 4; }
        else s = p / (2 * Mathf.PI) * Mathf.Asin(end / a);
        if (value < 1) return -0.5f * (a * Mathf.Pow(2, 10 * (value -= 1)) * Mathf.Sin((value * d - s) * (2 * Mathf.PI) / p)) + start;
        return a * Mathf.Pow(2, -10 * (value -= 1)) * Mathf.Sin((value * d - s) * (2 * Mathf.PI) / p) * 0.5f + end + start;
    }
    private static float punch(float amplitude, float value)
    {
        if (value == 0) return 0;
        if (value == 1) return 0;
        float period = 0.3f;
        float s = period / (2 * Mathf.PI) * Mathf.Asin(0);
        return amplitude * Mathf.Pow(2, -10 * value) * Mathf.Sin((value * 1 - s) * (2 * Mathf.PI) / period);
    }
}
