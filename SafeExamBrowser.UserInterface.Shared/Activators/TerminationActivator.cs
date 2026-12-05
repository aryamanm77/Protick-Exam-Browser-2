/*
 * Copyright (c) 2022 ETH Zürich, Educational Development and Technology (LET)
 * 
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 */

using System;
using System.Windows.Input;
using SafeExamBrowser.Logging.Contracts;
using SafeExamBrowser.UserInterface.Contracts.Shell;
using SafeExamBrowser.UserInterface.Contracts.Shell.Events;
using SafeExamBrowser.WindowsApi.Contracts;
using SafeExamBrowser.WindowsApi.Contracts.Events;

namespace SafeExamBrowser.UserInterface.Shared.Activators
{
	public class TerminationActivator : KeyboardActivator, ITerminationActivator
	{
		private static readonly TimeSpan QuickExitWindow = TimeSpan.FromSeconds(4);

		private bool Q, LeftCtrl, RightCtrl, LeftShift, RightShift;
		private bool allowStandardTermination = true;
		private bool quickExitEnabled;
		private bool quickExitRequiresCtrl;
		private bool quickExitRequiresAlt;
		private bool quickExitRequiresShift;
		private Key quickExitKey = Key.None;
		private int quickExitTargetCount = 5;
		private int quickExitCurrentCount;
		private bool quickExitKeyDown;
		private DateTime lastQuickExitPress = DateTime.MinValue;
		private ILogger logger;

		public event ActivatorEventHandler Activated;
		public event ActivatorEventHandler QuickExitActivated;

		public TerminationActivator(ILogger logger, INativeMethods nativeMethods) : base(nativeMethods)
		{
			this.logger = logger;
		}

		public void ConfigureQuickExit(bool allowStandardTermination, bool enabled, string shortcutKey, int pressCount)
		{
			this.allowStandardTermination = allowStandardTermination;
			this.quickExitEnabled = enabled;
			this.quickExitTargetCount = Math.Max(1, pressCount);
			this.quickExitCurrentCount = 0;
			this.quickExitKeyDown = false;
			this.quickExitRequiresCtrl = false;
			this.quickExitRequiresAlt = false;
			this.quickExitRequiresShift = false;
			this.quickExitKey = Key.None;

			if (!string.IsNullOrWhiteSpace(shortcutKey))
			{
				var parts = shortcutKey.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);

				foreach (var rawPart in parts)
				{
					var part = rawPart.Trim();

					if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || part.Equals("Control", StringComparison.OrdinalIgnoreCase))
					{
						quickExitRequiresCtrl = true;
					}
					else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase))
					{
						quickExitRequiresAlt = true;
					}
					else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase))
					{
						quickExitRequiresShift = true;
					}
					else if (Enum.TryParse<Key>(part, true, out var parsedKey))
					{
						quickExitKey = parsedKey;
					}
				}
			}
		}

		protected override void OnBeforeResume()
		{
			Q = false;
			LeftCtrl = false;
			RightCtrl = false;
			LeftShift = false;
			RightShift = false;
			quickExitKeyDown = false;
			quickExitCurrentCount = 0;
		}

		protected override bool Process(Key key, KeyModifier modifier, KeyState state)
		{
			var changed = false;
			var pressed = state == KeyState.Pressed;

			if (quickExitEnabled && quickExitKey != Key.None && key == quickExitKey)
			{
				if (pressed)
				{
					var ctrlDown = modifier.HasFlag(KeyModifier.Ctrl) || LeftCtrl || RightCtrl;
					var altDown = modifier.HasFlag(KeyModifier.Alt);
					var shiftDown = LeftShift || RightShift;

					if (!quickExitKeyDown &&
						(!quickExitRequiresCtrl || ctrlDown) &&
						(!quickExitRequiresAlt || altDown) &&
						(!quickExitRequiresShift || shiftDown))
					{
						quickExitKeyDown = true;
						var now = DateTime.UtcNow;

						if (now - lastQuickExitPress > QuickExitWindow)
						{
							quickExitCurrentCount = 0;
						}

						quickExitCurrentCount++;
						lastQuickExitPress = now;

						if (quickExitCurrentCount >= quickExitTargetCount)
						{
							quickExitCurrentCount = 0;
							logger.Info("Detected quick exit shortcut sequence.");
							QuickExitActivated?.Invoke();
							return true;
						}
					}
				}
				else
				{
					quickExitKeyDown = false;
				}
			}

			switch (key)
			{
				case Key.Q:
					changed = Q != pressed;
					Q = pressed;
					break;
				case Key.LeftCtrl:
					changed = LeftCtrl != pressed;
					LeftCtrl = pressed;
					break;
				case Key.RightCtrl:
					changed = RightCtrl != pressed;
					RightCtrl = pressed;
					break;
				case Key.LeftShift:
					LeftShift = pressed;
					break;
				case Key.RightShift:
					RightShift = pressed;
					break;
			}

			if (allowStandardTermination && Q && (LeftCtrl || RightCtrl) && changed && !modifier.HasFlag(KeyModifier.Alt))
			{
				logger.Debug("Detected termination sequence.");
				Activated?.Invoke();

				return true;
			}

			return false;
		}
	}
}
