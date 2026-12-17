using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace Z_Ui.Base
{
    public class UiParam
    {
    }
    public class UiCtrl
    {
        public static string name = "Ui";
        public UiHolder uiHolder;
        public GameObject gameObject => uiHolder?.gameObject;
        public bool inited;

        public bool showed;

        public bool active
        {
            get
            {
                try
                {
                    return inited&&gameObject != null && uiHolder != null && gameObject.activeInHierarchy && gameObject.activeSelf;
                }
                catch (Exception e)
                {
                    Debug.LogError(e);
                    return false;
                }
            }
        }


        public RectTransform rect => uiHolder?.gameObject?.GetComponent<RectTransform>();
        public virtual void BindHolderRecursively(UiHolder uiHolder)
        {
            this.uiHolder = uiHolder;
            uiHolder.ctrl = this;
        }
        public virtual void SetParam(UiParam param)
        {

        }
        public virtual void OnCreate()
        {

        }
        public virtual void OnEnable()
        {

        }
        public virtual void OnShow()
        {

        }
        public virtual void OnUpdate()
        {

        }

        public virtual void OnHide()
        {

        }
        public virtual void OnDisable()
        {

        }
        public virtual UiTransitionStyle TransitionStyle => UiTransitionStyle.Default;
        public virtual void Close()
        {
            if (gameObject == null)
                return;
            var style = UiTransitionPolicy.Resolve(this);
            if (style != UiTransitionStyle.None && style != UiTransitionStyle.FastFade && gameObject.activeInHierarchy)
            {
                UiTransitionRunner.GetOrAdd(gameObject).PlayClose(style, () =>
                {
                    if (gameObject != null)
                        gameObject.SetActive(false);
                });
                return;
            }
            CloseImmediate();
        }
        public void CloseImmediate()
        {
            if (gameObject == null)
                return;
            if (gameObject.TryGetComponent<UiTransitionRunner>(out var runner))
                runner.SnapReset();
            gameObject.SetActive(false);
        }
        public void SetShow(bool active, UiParam param = null)
        {
            if (uiHolder != null && uiHolder.gameObject != null)
            {
                SetParam(param);
                if (active)
                {
                    var wasClosing = uiHolder.gameObject.TryGetComponent<UiTransitionRunner>(out var existingRunner) && existingRunner.IsClosing;
                    var wasActive = this.active && !wasClosing;
                    if (wasClosing)
                    {
                        existingRunner.SnapReset();
                        OnShow();
                    }
                    else if (wasActive)
                    {
                        OnShow();
                    }
                    else
                    {
                        uiHolder.gameObject.SetActive(true);
                    }

                    if (!wasActive)
                    {
                        var style = UiTransitionPolicy.Resolve(this);
                        if (style != UiTransitionStyle.None)
                        {
                            UiTransitionRunner.GetOrAdd(uiHolder.gameObject).PlayOpen(style);
                        }
                    }
                }
                else
                {
                    Close();
                }
            }
        }
    }
}