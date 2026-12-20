#if UNITY_ANDROID
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// APK and closed-test AAB only. The Android gradle project receives the native
// code only during this build. Nothing is linked into WebGL or the Editor.
public sealed class SkyAndroidBuild : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 300;
    public const string Package = "com.arcnote.skygunrace";
    const string DemoApp = "ca-app-pub-3940256099942544~3347511713";
    const string DemoUnit = "ca-app-pub-3940256099942544/1033173712";
    const string Version = "0.9.2";
    const int Code = 3;
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
    static string Env(string name) => Environment.GetEnvironmentVariable("SGR_" + name);
    static string Required(string name) => !string.IsNullOrWhiteSpace(Env(name)) ? Env(name) :
        throw new BuildFailedException("Missing SGR_" + name);

    public static void Build()
    {
        if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
            throw new BuildFailedException("Use -buildTarget Android");
        bool bundle = Required("FORMAT") == "aab";
        var output=Path.GetFullPath(Required("OUTPUT"));
        if(!output.EndsWith(bundle ? ".aab":".apk",StringComparison.OrdinalIgnoreCase))
            throw new BuildFailedException("Unexpected output file");
        bool sign=!string.IsNullOrEmpty(Env("STORE_FILE"));
        if(bundle && !sign) throw new BuildFailedException("Upload key required");
        var target=NamedBuildTarget.Android;
        var previousProduct=PlayerSettings.productName;
        var previousVersion=PlayerSettings.bundleVersion;
        var previousIcon=PlayerSettings.GetIcons(NamedBuildTarget.Unknown,IconKind.Any);
        var previousKey=PlayerSettings.Android.keystoreName;
        var previousAlias=PlayerSettings.Android.keyaliasName;
        var custom=PlayerSettings.Android.useCustomKeystore;
        var previousBundle=EditorUserBuildSettings.buildAppBundle;
        try
        {
            EditorUserBuildSettings.buildAppBundle=bundle;
            EditorUserBuildSettings.exportAsGoogleAndroidProject=false;
            PlayerSettings.productName="スカイガンレース";
            PlayerSettings.bundleVersion=Version;
            PlayerSettings.SetApplicationIdentifier(target,Package);
            PlayerSettings.SetScriptingBackend(target,ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.bundleVersionCode=Code;
            PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion=(AndroidSdkVersions)25;
            PlayerSettings.Android.targetSdkVersion=(AndroidSdkVersions)36;
            var icon=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Editor/SkyIcon.png");
            if(!icon) throw new BuildFailedException("Missing app icon");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown,new[]{icon},IconKind.Any);
            PlayerSettings.Android.useCustomKeystore=sign;
            if(sign)
            {
                PlayerSettings.Android.keystoreName=Required("STORE_FILE");
                PlayerSettings.Android.keyaliasName="upload";
                PlayerSettings.Android.keystorePass=Required("STORE_PASS");
                PlayerSettings.Android.keyaliasPass=Required("STORE_PASS");
            }
            if(PlayerSettings.GetApplicationIdentifier(target)!=Package)
                throw new BuildFailedException("Incorrect Android package");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=new[]{"Assets/Scenes/Main.unity"},target=BuildTarget.Android,
                locationPathName=output,options=BuildOptions.None,
                extraScriptingDefines=new[]{"SGR_ANDROID_ADS","SGR_GOOGLE_PLAY"}
            });
            if(report==null || report.summary.result!=BuildResult.Succeeded)
                throw new BuildFailedException("Android build failed");
            Debug.Log("SkyAndroid build OK " + Version + " / " + Code);
        }
        finally
        {
            PlayerSettings.Android.keystorePass=PlayerSettings.Android.keyaliasPass="";
            PlayerSettings.Android.keystoreName=previousKey;
            PlayerSettings.Android.keyaliasName=previousAlias;
            PlayerSettings.Android.useCustomKeystore=custom;
            PlayerSettings.productName=previousProduct;
            PlayerSettings.bundleVersion=previousVersion;
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown,previousIcon,IconKind.Any);
            EditorUserBuildSettings.buildAppBundle=previousBundle;
        }
    }

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        if(string.IsNullOrEmpty(Env("FORMAT"))) return;
        string app=Env("ADMOB_APP")??DemoApp;
        string unit=Env("ADMOB_UNIT")??DemoUnit;
        if(!Regex.IsMatch(app,@"^ca-app-pub-\d{16}~\d{10}$") ||
           !Regex.IsMatch(unit,@"^ca-app-pub-\d{16}/\d{10}$"))
            throw new BuildFailedException("Invalid AdMob configuration");
        if(unit!=DemoUnit && (app==DemoApp || Env("TEST_VERSION")!=Version))
            throw new BuildFailedException("Confirm AdMob test mode for this version before using own unit");
        var gradle=Path.Combine(path,"build.gradle");
        string text=File.ReadAllText(gradle);
        const string start="// SKY GUN RACE ads";
        var old=text.IndexOf(start,StringComparison.Ordinal);
        if(old>=0) text=text.Substring(0,old);
        File.WriteAllText(gradle,text.TrimEnd()+"\n"+start+@"
dependencies {
    implementation 'com.google.android.gms:play-services-ads:25.5.0'
    implementation 'com.google.android.ump:user-messaging-platform:4.0.0'
    implementation 'com.android.billingclient:billing:9.2.1'
}
",Utf8);
        var props=Path.GetFullPath(Path.Combine(path,"..","gradle.properties"));
        if(!File.ReadAllText(props).Contains("android.useAndroidX=true"))
            File.AppendAllText(props,"\nandroid.useAndroidX=true\n",Utf8);
        var src=Path.Combine(path,"src","main");
        var dir=Path.Combine(src,"java","com","arcnote","sky");
        Directory.CreateDirectory(dir);
        File.Copy(Path.GetFullPath("Tools/AndroidRelease/RaceAds.java"), Path.Combine(dir,"RaceAds.java"),true);
        File.Copy(Path.GetFullPath("Tools/AndroidRelease/RaceBilling.java"), Path.Combine(dir,"RaceBilling.java"),true);
        File.WriteAllText(Path.Combine(dir,"RaceAdConfig.java"),
            "package com.arcnote.sky; final class RaceAdConfig { static final String UNIT=\""+unit+"\"; }\n",Utf8);

        var manifest=Path.Combine(src,"AndroidManifest.xml");
        var doc=XDocument.Load(manifest);
        XNamespace android="http://schemas.android.com/apk/res/android";
        var application=doc.Root.Element("application");
        void Meta(string key,string value)
        {
            foreach(var node in application.Elements("meta-data"))
                if((string)node.Attribute(android+"name")==key)
                { node.SetAttributeValue(android+"value",value); return; }
            application.Add(new XElement("meta-data",new XAttribute(android+"name",key),
                new XAttribute(android+"value",value)));
        }
        Meta("com.google.android.gms.ads.APPLICATION_ID",app);
        Meta("com.google.android.gms.ads.DELAY_APP_MEASUREMENT_INIT","true");
        doc.Save(manifest);
        // The launcher has final manifest-merge priority over all SDK libraries.
        var launcher=Path.Combine(path,"..","launcher","src","main","AndroidManifest.xml");
        var main=XDocument.Load(launcher);
        XNamespace tools="http://schemas.android.com/tools";
        main.Root.SetAttributeValue(XNamespace.Xmlns+"tools", tools.NamespaceName);
        foreach(string name in new[] {
            "com.google.android.gms.permission.AD_ID", "android.permission.ACCESS_ADSERVICES_AD_ID",
            "android.permission.ACCESS_ADSERVICES_ATTRIBUTION", "android.permission.ACCESS_ADSERVICES_TOPICS",
            "android.permission.ACCESS_ADSERVICES_CUSTOM_AUDIENCE" })
        {
            foreach(var item in new System.Collections.Generic.List<XElement>(main.Root.Elements("uses-permission")))
                if((string)item.Attribute(android+"name")==name) item.Remove();
            main.Root.AddFirst(new XElement("uses-permission",new XAttribute(android+"name",name),
                new XAttribute(tools+"node","remove")));
        }
        main.Save(launcher);
        Debug.Log("Google Play Billing + Android interstitial + UMP enabled, "+(unit==DemoUnit?"demo unit":"test version"));
    }
}
#endif
