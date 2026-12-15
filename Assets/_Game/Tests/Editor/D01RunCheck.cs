using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using FateRogue.Cards;
using FateRogue.Progression;
using System.Linq;
using FateRogue.Combat;
using FateRogue.Player;
using FateRogue.Rooms;
using Object = UnityEngine.Object;

namespace FateRogue.Tests
{
    public static class D01RunCheck
    {
        const string Flag = "FateRogue.D01";
        public static void Run()
        {
            EditorSceneManager.OpenScene(DemoBuilder.Path);
            SessionState.SetBool(Flag,true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Flag,false)) return;
                SessionState.EraseBool(Flag);
                if (Application.isBatchMode)
                {
                    double deadline = EditorApplication.timeSinceStartup + 75;
                    EditorApplication.update += () =>
                    {
                        if (EditorApplication.isPaused || EditorApplication.timeSinceStartup > deadline)
                            EditorApplication.Exit(1);
                    };
                }
                Verify();
            };
        }

        static void Check(bool ok,string label)
        {
            if (!ok) throw new InvalidOperationException(label);
            Debug.Log("D01 "+label);
        }

        static async Awaitable Frames(int n=4)
        {
            while(n-- > 0) await Awaitable.NextFrameAsync();
        }

        static void VerifyBuild()
        {
            int links = 0;
            var seen = new System.Collections.Generic.HashSet<RunBuild.Perk>();
            for (int seed = 0; seed < 3000; seed++)
            {
                var build = new RunBuild(seed);
                build.Roll();
                var first = build.Offers[0];
                seen.Add(first.Id);
                if (build.Offers.Select(p => p.Family).Distinct().Count() != 3 ||
                    !build.Take(0) || build.Take(0)) throw new Exception("首轮或重复领取异常");
                build.Roll();
                var options = build.Offers.ToArray();
                build.Roll();
                if (!options.SequenceEqual(build.Offers) || options.Length != 3 ||
                    options.Select(p => p.Id).Distinct().Count() != 3 ||
                    options.Any(p => p.Id == first.Id) || options.Count(build.Links) > 1)
                    throw new Exception("二轮选项异常");
                int index = Array.FindIndex(options, build.Links);
                if (index >= 0) links++;
                if (!build.Take(Math.Max(0,index)) || build.Paired(first.Family) != (index >= 0))
                    throw new Exception("联动判定异常");
            }
            Check(seen.Count == 9 && links > 2100 && links < 2400, $"抽取 3000 局，联动出现 {links} 局");
        }

        static async void Verify()
        {
            var mouse=InputSystem.AddDevice<Mouse>();
            var kb=InputSystem.AddDevice<Keyboard>();
            var settings=InputSystem.settings;
            var focus=settings.editorInputBehaviorInPlayMode;
            var background=settings.backgroundBehavior;
            int result=1;
            try
            {
                VerifyBuild();
                settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                async Awaitable Press(Key key)
                {
                    InputSystem.QueueStateEvent(kb,new KeyboardState(key));
                    await Frames(2);
                    InputSystem.QueueStateEvent(kb,new KeyboardState());
                    await Frames();
                }
                await Frames();
                var run=Object.FindFirstObjectByType<DemoRun>();
                Check(run.State==DemoRun.Phase.Title && run.gameObject.scene.buildIndex==0,"标题和构建入口");
                await Press(Key.Enter);
                var slots=Object.FindFirstObjectByType<CardSlots>();
                for(int i=1;i<=4;i++)
                {
                    var room=Object.FindFirstObjectByType<SingleCombatRoom>();
                    Check(run.State==DemoRun.Phase.Fight && run.Wave==i && room.AliveEnemyCount==new[]{3,4,3,1}[i-1],"第"+i+"战");
                    if(i==1)
                    {
                        await Press(Key.F);
                        Check(Time.timeScale==0 && slots.GetComponent<CardPlayController>().IsPlaying,"F 时停");
                        await Press(Key.Escape);
                        Check(Time.timeScale==1 && slots.GetCard(0),"取消保牌");
                    }
                    if(i==3)
                    {
                        await Press(Key.F);
                        float ready=Time.unscaledTime+.3f;
                        while(Time.unscaledTime<ready) await Frames(1);
                        float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
                        void Move(Vector2 p,bool held) => InputSystem.QueueStateEvent(mouse,
                            new MouseState{position=p}.WithButton(MouseButton.Left,held));
                        var enemy=room.Enemies[0];
                        var health=enemy.GetComponent<Health>();
                        var before=health.CurrentHealth;
                        var point=Camera.main.WorldToScreenPoint(enemy.transform.position+Vector3.up*.7f);
                        Move(new Vector2(Screen.width*.5f+79*scale,155*scale),true);
                        await Frames();
                        Move(point,true);
                        await Frames();
                        Check(slots.GetComponent<CardPlayController>().HighlightedCollider,"拖牌锁定精英");
                        Move(point,false);
                        await Frames();
                        double end=Time.realtimeSinceStartupAsDouble+2;
                        while(Time.timeScale==0 && Time.realtimeSinceStartupAsDouble<end) await Frames(1);
                        Check(Time.timeScale==1 && health.CurrentHealth==before-25 && slots.GetCard(0) && !slots.GetCard(1),"补充卡消耗一次并扣血");
                    }
                    // 只预置残血，最后一击必须经过玩家输入、连招判伤和同步清场回调。
                    for(int j=1;j<room.Enemies.Count;j++)
                        room.Enemies[j].GetComponent<Health>().TryApplyDamage(99999);
                    var last=room.Enemies[0];
                    last.SetTarget(null);
                    var remaining=last.GetComponent<Health>();
                    remaining.TryApplyDamage(remaining.CurrentHealth-1);
                    var hero=Object.FindFirstObjectByType<PlayerCombat>();
                    last.transform.position=hero.transform.position+Vector3.forward*1.55f;
                    Physics.SyncTransforms();
                    Vector2 aim=Camera.main.WorldToScreenPoint(last.transform.position);
                    string exception=null;
                    void Observe(string message,string stack,LogType type)
                    {
                        if(type==LogType.Exception) exception=message;
                    }
                    Application.logMessageReceived+=Observe;
                    try
                    {
                        InputSystem.QueueStateEvent(mouse,new MouseState{position=aim}.WithButton(MouseButton.Left));
                        await Frames(2);
                        InputSystem.QueueStateEvent(mouse,new MouseState{position=aim});
                        double limit=Time.realtimeSinceStartupAsDouble+3;
                        while(run.State==DemoRun.Phase.Fight && Time.realtimeSinceStartupAsDouble<limit)
                            await Frames(1);
                        Check(exception==null && remaining.IsDead && room.AliveEnemyCount==0
                            && !hero.enabled && Time.timeScale==1,"第"+i+"战普攻清场并恢复时间 "+exception);
                    }
                    finally { Application.logMessageReceived-=Observe; }
                    await Frames();
                    if(i==2)
                    {
                        Check(run.State==DemoRun.Phase.Supply && slots.GetCard(1),"补卡");
                        await Press(Key.Enter);
                    }
                    else if(i!=4)
                    {
                        Check(run.State==DemoRun.Phase.Upgrade,"强化");
                        await Press(i==1?Key.Digit1:Key.Digit2);
                    }
                }
                Check(run.State==DemoRun.Phase.Victory,"胜利");
                await Press(Key.R);
                await Frames(10);
                run=Object.FindFirstObjectByType<DemoRun>();
                Check(run.State==DemoRun.Phase.Title && !Object.FindFirstObjectByType<CardSlots>().GetCard(1),"胜利重开清空奖励");
                await Press(Key.Enter);
                Object.FindFirstObjectByType<PlayerDamageReceiver>().TryApplyDamage(99999);
                await Frames();
                Check(run.State==DemoRun.Phase.Defeat,"战败");
                await Press(Key.R);
                await Frames(10);
                Check(Object.FindFirstObjectByType<DemoRun>().State==DemoRun.Phase.Title && Time.timeScale==1,"战败重开");
                result=0;
            }
            catch(Exception ex){Debug.LogException(ex);}
            finally
            {
                settings.editorInputBehaviorInPlayMode=focus;
                settings.backgroundBehavior=background;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(kb);
                EditorApplication.Exit(result);
            }
        }
    }
}
