using System;
using FateRogue.Core;
using FateRogue.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FateRogue.Tests
{
    public static class FoundationCheck
    {
        const string Key="FateRogue.P205";
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            SessionState.SetBool(Key,true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (!SessionState.GetBool(Key,false) || state != PlayModeStateChange.EnteredPlayMode) return;
                SessionState.EraseBool(Key);
                Test();
            };
        }

        static async void Test()
        {
            float old=Time.timeScale;
            int result=1;
            try
            {
                var spec=ScriptableObject.CreateInstance<AttackDefinition>();
                Require(!spec.CanBuffer(.05f) && spec.CanBuffer(.25f) && !spec.CanBuffer(spec.Duration));
                var gate=new AttackInputGate();
                Require(gate.Sample(true,false) && !gate.Sample(true,true) && !gate.Sample(true,false)
                    && !gate.Sample(false,false) && gate.Sample(true,false));
                Time.timeScale=.65f;
                var stop=new GameObject("顿帧").AddComponent<HitStop>();
                stop.Request(.06f);
                using(WorldPause.Shared.AcquirePause())
                {
                    double start=Time.timeAsDouble;
                    double end=Time.realtimeSinceStartupAsDouble+.15;
                    while(Time.realtimeSinceStartupAsDouble<end)await Awaitable.NextFrameAsync();
                    await Awaitable.NextFrameAsync();
                    Require(Time.timeScale==0 && Time.timeAsDouble==start);
                }
                Require(Time.timeScale==.65f);
                using(WorldPause.Shared.AcquirePause())stop.Request(1);
                Require(Time.timeScale==0);
                stop.enabled=false;
                Require(Time.timeScale==.65f);
                Debug.Log("P205 动作缓冲、按住隔离、双向暂停重叠、停用清理和倍率恢复通过");
                result=0;
            }
            catch(Exception ex){Debug.LogException(ex);}
            finally{Time.timeScale=old; EditorApplication.Exit(result);}
        }

        static void Require(bool value)
        {
            if(!value) throw new InvalidOperationException("P205 验收失败");
        }
    }
}
