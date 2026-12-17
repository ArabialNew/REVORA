using System;
using System.Collections.Generic;
using System.Linq;
using Revora;
using UnityEditor;
using UnityEngine;

public static class DriverImport {
    const string Dir="Assets/Driver/";
    static Texture2D Map(int index,bool normal){
        string path=Dir+"Textures/Driver_"+index+(normal||index==8?".png":".jpg");
        var imp=(TextureImporter)AssetImporter.GetAtPath(path);
        var type=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        if(imp.textureType!=type || imp.maxTextureSize!=1024){
            imp.textureType=type;
            imp.maxTextureSize=1024;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material MaterialFor(string name){
        int index=name switch {
            "AvatarBody"=>0,"AvatarEyelashes"=>-1,"AvatarHead"=>2,
            "AvatarLeftEyeball" or "AvatarRightEyeball"=>4,
            "AvatarTeethLower" or "AvatarTeethUpper"=>6,"haircut"=>8,
            "outfit_bottom"=>10,"outfit_shoes"=>12,"outfit_top"=>14,
            _=>throw new Exception("Unknown driver mesh "+name)
        };
        var path=Dir+"Materials/"+name+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat){
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat,path);
        }
        if(index>=0){
            mat.SetTexture("_BaseMap",Map(index,false));
            mat.SetTexture("_BumpMap",Map(index+1,true));
            mat.SetFloat("_BumpScale",.65f);
            mat.EnableKeyword("_NORMALMAP");
        }else mat.SetColor("_BaseColor",Color.black);
        mat.SetFloat("_Smoothness",index==4?.64f:.21f);
        mat.SetFloat("_Cull",0);
        if(index==14 || index==10){
            mat.SetColor("_BaseColor",index==14?new Color(.31f,.37f,.55f):new Color(.16f,.19f,.26f));
            mat.SetFloat("_BumpScale",1.14f);
        }
        if(index==8){
            mat.SetFloat("_AlphaClip",0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType","Opaque");
            mat.renderQueue=2000;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static SkinnedMeshRenderer CockpitNeck(SkinnedMeshRenderer head){
        // The FBX joins the neck to the head, not to the torso. Retain the
        // original lower skin rings, UVs and bone weights below the jaw.
        var original=head.sharedMesh;
        var rest=new Mesh();
        head.BakeMesh(rest);
        var heights=rest.vertices.Select(p=>head.transform.TransformPoint(p).y).ToArray();
        UnityEngine.Object.DestroyImmediate(rest);
        float jaw=Mathf.Lerp(heights.Min(),heights.Max(),.272f);
        var triangles=original.triangles;
        var remap=new Dictionary<int,int>();
        var source=new List<int>();
        var indices=new List<int>();
        for(int j=0;j<triangles.Length;j+=3){
            if(heights[triangles[j]]>jaw || heights[triangles[j+1]]>jaw || heights[triangles[j+2]]>jaw)continue;
            for(int k=0;k<3;k++){
                int vertex=triangles[j+k];
                if(!remap.TryGetValue(vertex,out int index)){
                    index=source.Count;remap.Add(vertex,index);source.Add(vertex);
                }
                indices.Add(index);
            }
        }
        if(indices.Count<60 || indices.Count>triangles.Length/2)throw new Exception("Driver neck selection failed");
        T[] Subset<T>(T[] values)=>source.Select(i=>values[i]).ToArray();
        var neck=new Mesh{name="Driver • lower neck",vertices=Subset(original.vertices),normals=Subset(original.normals),
            tangents=Subset(original.tangents),uv=Subset(original.uv),bindposes=original.bindposes,boneWeights=Subset(original.boneWeights)};
        neck.SetTriangles(indices,0);
        var skin=new GameObject("Cockpit neckline"){layer=8}.AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(head.transform,false);
        skin.sharedMesh=neck;skin.bones=head.bones;skin.rootBone=head.rootBone;
        skin.sharedMaterial=head.sharedMaterial;skin.updateWhenOffscreen=true;
        skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        skin.enabled=false;
        Debug.Log($"NECK {source.Count} vertices, {indices.Count/3} triangles, native driver material");
        return skin;
    }

    public static SeatedDriver Attach(M6Drive car,Transform gas,Transform brake){
        const string model=Dir+"Driver.fbx";
        var imp=(ModelImporter)AssetImporter.GetAtPath(model);
        imp.animationType=ModelImporterAnimationType.Generic;
        imp.importAnimation=false;
        imp.optimizeGameObjects=false;
        imp.importNormals=ModelImporterNormals.Import;
        imp.SaveAndReimport();
        var avatar=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(model),car.transform);
        avatar.name="Driver";
        var animator=avatar.GetComponent<Animator>();
        if(animator)UnityEngine.Object.DestroyImmediate(animator);
        var all=avatar.GetComponentsInChildren<Transform>();
        Transform Bone(string name)=>all.Single(t=>t.name==name);
        var hips=Bone("Hips");
        Vector3 up=Bone("Head").position-hips.position;
        var right=Bone("RightArm").position-Bone("LeftArm").position;
        var facing=Vector3.Cross(right,up).normalized;
        avatar.transform.rotation=Quaternion.Inverse(Quaternion.LookRotation(facing,up))*avatar.transform.rotation;
        avatar.transform.localScale*=.657f/up.magnitude;
        avatar.transform.position+=new Vector3(-.397f,.399f,-.016f)-hips.position;
        if(Bone("LeftEye").position.z<Bone("Head").position.z)throw new Exception("Driver faces backwards");
        if(!AssetDatabase.IsValidFolder(Dir+"Materials"))AssetDatabase.CreateFolder("Assets/Driver","Materials");
        var skins=avatar.GetComponentsInChildren<SkinnedMeshRenderer>();
        if(skins.Length!=11)throw new Exception("Expected eleven driver meshes: "+skins.Length);
        foreach(var skin in skins){
            skin.gameObject.layer=8;
            skin.sharedMaterial=MaterialFor(skin.sharedMaterial.name);
            skin.updateWhenOffscreen=true;
            skin.quality=SkinQuality.Bone4;
        }
        var driver=avatar.AddComponent<SeatedDriver>();
        driver.gasPedal=gas;driver.brakePedal=brake;
        Transform Mount(string name,Vector3 position){
            var t=new GameObject(name).transform;
            t.SetParent(car.transform,false);t.localPosition=position;return t;
        }
        driver.footRest=Mount("Rest",new Vector3(-.621f,.38f,.922f));
        driver.face=skins.Where(s=>s.sharedMaterial.name=="haircut" ||
            (s.sharedMaterial.name.StartsWith("Avatar") && s.sharedMaterial.name!="AvatarBody")).ToArray();
        driver.neckline=CockpitNeck(skins.Single(s=>s.sharedMaterial.name=="AvatarHead"));
        driver.Bind();
        driver.Animate(car);
        Debug.Log($"Driver: {skins.Length} skins, seat {hips.position:F3}, eyes {driver.EyePoint:F3}, grip error {driver.GripError:F4} m");
        return driver;
    }
}
