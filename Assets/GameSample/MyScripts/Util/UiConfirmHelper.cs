using System;
using System.Collections.Generic;
using Z_Text;
using Z_Ui.Notify;

namespace Ui
{
    public static class UiConfirmHelper
    {
        public static void ConfirmDelete(string targetName, Action onConfirm)
        {
            if (onConfirm == null)
                return;

            string content;
            if (!string.IsNullOrWhiteSpace(targetName))
            {
                var format = TextManager.instance.GetTxt("delete confirm format");
                content = !string.IsNullOrEmpty(format) && format.Contains("{0}")
                    ? string.Format(format, targetName)
                    : TextManager.instance.GetTxt("delete confirm");
            }
            else
            {
                content = TextManager.instance.GetTxt("delete confirm");
            }

            NotifyManager.instance.AddPopup(
                TextManager.instance.GetTxt("delete"),
                content,
                true,
                new List<string>() { TextManager.instance.GetTxt("yes"), TextManager.instance.GetTxt("no") },
                new List<Func<bool>>()
                {
                    () =>
                    {
                        onConfirm();
                        return true;
                    },
                    () => true
                },
                true);
        }

        public static void ConfirmDrop(string itemName, int amount, Action onConfirm)
        {
            if (onConfirm == null)
                return;

            string content;
            if (!string.IsNullOrWhiteSpace(itemName) && amount > 0)
            {
                var format = TextManager.instance.GetTxt("drop confirm format");
                content = !string.IsNullOrEmpty(format) && format.Contains("{0}") && format.Contains("{1}")
                    ? string.Format(format, itemName, amount)
                    : TextManager.instance.GetTxt("drop confirm");
            }
            else
            {
                content = TextManager.instance.GetTxt("drop confirm");
            }

            NotifyManager.instance.AddPopup(
                TextManager.instance.GetTxt("drop"),
                content,
                true,
                new List<string>() { TextManager.instance.GetTxt("yes"), TextManager.instance.GetTxt("no") },
                new List<Func<bool>>()
                {
                    () =>
                    {
                        onConfirm();
                        return true;
                    },
                    () => true
                },
                true);
        }

        public static void ConfirmUnsavedExit(Action onSaveAndExit, Action onDiscardAndExit)
        {
            NotifyManager.instance.AddPopup(
                TextManager.instance.GetTxt("savePopupTitle"),
                TextManager.instance.GetTxt("unsavedExitConfirm"),
                true,
                new List<string>() { TextManager.instance.GetTxt("yes"), TextManager.instance.GetTxt("no") },
                new List<Func<bool>>()
                {
                    () =>
                    {
                        onSaveAndExit?.Invoke();
                        return true;
                    },
                    () =>
                    {
                        onDiscardAndExit?.Invoke();
                        return true;
                    }
                },
                true);
        }
    }
}
