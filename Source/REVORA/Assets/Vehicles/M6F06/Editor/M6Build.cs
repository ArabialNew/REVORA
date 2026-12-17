using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Revora;

public static class M6Build {
    const string View="Assets/Scenes/CedarDrive.unity";

    public static void TestDrive(){
        PrepareScene();
        Play();
    }

    [MenuItem("REVORA/Play M5")]
    public static void Play(){
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        if(EditorSceneManager.GetActiveScene().path!=View){
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(View);
        }
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("REVORA/Refresh vehicle scene")]
    public static void RefreshScene(){
        if(!EditorApplication.isPlayingOrWillChangePlaymode && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())PrepareScene();
    }

    public static void PrepareScene(){
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/CedarWalk.unity");
        var controls=new GameObject("REVORA • Cedar Pass").AddComponent<M6View>();
        controls.m6=CreateG90();
        controls.pass=UnityEngine.Object.FindAnyObjectByType<CedarWalk>();
        if(!controls.m6||!controls.pass||!Camera.main)throw new Exception("Missing vehicle, pass or camera");
        string cube="Assets/Vehicles/M6F06/Lake.hdr";
        RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture=AssetDatabase.LoadAssetAtPath<Cubemap>(cube);
        if(!RenderSettings.customReflectionTexture)throw new Exception("Missing reflection data");
        RenderSettings.reflectionIntensity=.155f;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.24f,.34f,.49f);
        RenderSettings.ambientEquatorColor=new Color(.142f,.205f,.31f);
        RenderSettings.ambientGroundColor=new Color(.082f,.094f,.137f);
        RenderSettings.sun.transform.rotation=Quaternion.LookRotation(new Vector3(-.13f,-.29f,-1));
        RenderSettings.sun.color=new Color(.54f,.72f,1);
        RenderSettings.sun.intensity=.33f;
        RenderSettings.sun.shadowStrength=.94f;
        RenderSettings.sun.shadowBias=.035f;
        RenderSettings.sun.shadowNormalBias=.23f;
        RenderSettings.sun.shadowNearPlane=.1f;
        if(!EditorSceneManager.SaveScene(scene,View))throw new Exception("Cannot save CedarDrive");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(View,true)};
        AssetDatabase.SaveAssets();
    }

    static M6Drive CreateG90(){
        var root=new GameObject("M5 G90");
        var rb=root.AddComponent<Rigidbody>();
        rb.mass=2585;rb.interpolation=RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        var hull=root.AddComponent<BoxCollider>();
        hull.center=new Vector3(0,.51f,0);hull.size=new Vector3(1.94f,.72f,5.04f);
        var roof=root.AddComponent<BoxCollider>();
        roof.center=new Vector3(0,1.13f,-.28f);roof.size=new Vector3(1.52f,.49f,2.38f);
        var car=root.AddComponent<M6Drive>();
        car.lamps=root.AddComponent<VehicleLights>();car.lamps.lowBeam=true;
        car.glassShader=Shader.Find("REVORA/Automotive Glass");
        car.mirrorShader=Shader.Find("REVORA/Mirrors");
        Transform Point(string name,Vector3 position){
            var t=new GameObject(name).transform;
            t.SetParent(root.transform,false);t.localPosition=position;return t;
        }
        car.wheels=new WheelCollider[4];
        for(int i=0;i<4;i++){
            float x=(i%2==0?-1:1)*(i<2?.842f:.81f);
            var w=Point("Suspension "+i,new Vector3(x,i<2?.463f:.476f,i<2?1.613f:-1.393f)).gameObject.AddComponent<WheelCollider>();
            w.radius=.37995f;w.mass=30;w.wheelDampingRate=.45f;w.suspensionDistance=.2f;
            car.wheels[i]=w;
        }
        car.steering=Point("Column",new Vector3(-.395f,.899f,.395f));
        var gas=Point("Accelerator",new Vector3(-.266f,.313f,.873f));
        var brake=Point("Brake",new Vector3(-.437f,.669f,1.006f));
        car.driver=DriverImport.Attach(car,gas,brake);
        return car;
    }
    [MenuItem("REVORA/Build Windows")]
    public static void Build(){
        if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        var args=Environment.GetCommandLineArgs();
        int index=Array.IndexOf(args,"-revoraTag");
        var tag=index<0?File.ReadAllLines("../Release.txt")[0]:args[index+1];
        if(!System.Text.RegularExpressions.Regex.IsMatch(tag,@"^v1\.0\.0-alpha\.[1-9][0-9]*\z"))
            throw new ArgumentException("Invalid REVORA version: "+tag);
        var previous=PlayerSettings.bundleVersion;
        try {
            PlayerSettings.bundleVersion=tag.Substring(1);
            BuildWindows(args);
        } finally {
            if(index>=0)PlayerSettings.bundleVersion=previous;
        }
    }

    static void BuildWindows(string[] args){
        PrepareScene();
        PlayerSettings.productName="REVORA";
        var target=UnityEditor.Build.NamedBuildTarget.Standalone;
        var icon=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/REVORA.png");
        var icons=Array.ConvertAll(PlayerSettings.GetIconSizes(target,IconKind.Application),size=>icon);
        if(icon && icons.Length>0)PlayerSettings.SetIcons(target,icons,IconKind.Application);
        PlayerSettings.SplashScreen.show=false;
        PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=720;
        PlayerSettings.defaultIsNativeResolution=false;
        PlayerSettings.runInBackground=false;
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.resizableWindow=true;
        AssetDatabase.SaveAssets();
        int i=Array.IndexOf(args,"-revoraOutput");
        var output=Path.GetFullPath(i>=0 && i+1<args.Length?args[i+1]:"../../Game/REVORA.exe");
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            scenes=new[]{View},locationPathName=output,target=BuildTarget.StandaloneWindows64,
            options=BuildOptions.CompressWithLz4
        });
        Debug.Log("REVORA BUILD "+report.summary.result+" "+output+" v"+PlayerSettings.bundleVersion);
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("REVORA build failed");
        var licenses=Path.Combine(Path.GetDirectoryName(output),"Licenses");
        Directory.CreateDirectory(licenses);
        foreach(var file in Directory.GetFiles("../../Licenses"))
            File.Copy(file,Path.Combine(licenses,Path.GetFileName(file)),true);
    }
}
