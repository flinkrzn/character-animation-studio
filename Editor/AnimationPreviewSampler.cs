using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace EasyCharacterAnimation
{
    internal sealed class AnimationPreviewSampler : IDisposable
    {
        PlayableGraph graph;
        Animator boundAnimator;
        AnimationClip boundClip;

        public void Sample(GameObject target,AnimationClip clip,float time)
        {
            var animator=target.GetComponent<Animator>();
            AnimationMode.BeginSampling();
            try
            {
                if(animator==null||animator.runtimeAnimatorController!=null)
                {
                    Dispose();AnimationMode.SampleAnimationClip(target,clip,time);return;
                }
                // SampleAnimationClip requires a controller when an Animator is present.
                if(!graph.IsValid()||boundAnimator!=animator||boundClip!=clip)
                {
                    Dispose();graph=PlayableGraph.Create("Character Studio Preview");
                    graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    var source=AnimationClipPlayable.Create(graph,clip);
                    AnimationPlayableOutput.Create(graph,"Preview",animator).SetSourcePlayable(source);
                    graph.Play();boundAnimator=animator;boundClip=clip;
                }
                AnimationMode.SamplePlayableGraph(graph,0,time);
            }
            finally{AnimationMode.EndSampling();}
        }

        public void Dispose()
        {
            if(graph.IsValid())graph.Destroy();
            graph=default;boundAnimator=null;boundClip=null;
        }
    }
}
