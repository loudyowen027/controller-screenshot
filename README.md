# Controller Screenshot

Take screenshots and record videos of your PC games with a button on your controller.
It works with Xbox, PlayStation, Switch and most other controllers, and you choose the button or combination yourself.

![The main window with an Xbox controller connected](docs/main.png)

## Download and run

1. Download `ControllerScreenshot.exe` from the [latest release](../../releases/latest).
2. Put it in any folder and open it. There is nothing to install.
3. Connect your controller and press **Home** (the Xbox or PS button).

It needs 64-bit Windows 10 or 11 and no administrator rights. The exe is not code-signed, so SmartScreen or your antivirus may warn about it. You can also [build it yourself](#build-from-source).

## Default buttons

| Press | What happens |
| --- | --- |
| **Home** once | Takes a screenshot |
| **Capture** once (Switch-type controllers) | Takes a screenshot |
| **Home** twice | Starts or stops a video |

The picture is taken the moment you press, even though the app waits a third of a second to see whether a second press follows.

## Choose your own buttons

Click **Change** or **Add shortcut**, press a button or hold several together, and let go. Then choose **Press once**, **Press twice** or **Hold**. Each action can have up to three shortcuts.

![Adding L1 + R1 + Cross as a shortcut](docs/new-shortcut.png)

The drawing lights up while you press, so you can check that every button is seen. Buttons with a shortcut have a yellow outline.

## Which controllers work

| Controller | How it is read |
| --- | --- |
| Xbox One, Series, 360, and anything in Xbox (XInput) mode | All buttons, including Home |
| DualShock 4, DualSense | All buttons, including PS and the touchpad click |
| Switch Pro Controller, Joy-Con, and controllers in Switch mode | All buttons, including Capture |
| Any other USB or Bluetooth gamepad or joystick | Numbered buttons 1 to 42 and the D-pad. Pick your button once with **Change**. |

![A controller with numbered buttons](docs/other-controller.png)

Tested on Windows 11 with virtual Xbox 360, DualShock 4 and unknown-brand controllers. The Switch and DualSense formats are checked with sample data only. If yours does not work, please open an issue with its name and how it is connected.

**Known limits**

- Windows does not pass on the Share button of Xbox Series controllers, or the Capture button of controllers in Xbox mode. Use Home or a combination instead.
- If Home also opens the Xbox Game Bar, turn that off in **Windows Settings > Gaming > Game Bar**. Steam has a similar option for the Guide button.
- A controller hidden by a tool such as HidHide is hidden from this app too.

## Screenshots and videos

- Screenshots are PNG files of the window in front, without its title bar. Videos are MP4 (H.264) with the PC's sound, at 30 or 60 fps and four quality levels. The microphone is never recorded.
- Everything is saved in `Videos\Controller Screenshot` unless you choose another folder.
- A quiet sound confirms each capture. While recording, a small red dot fades in and out in the corner. It is left out of the video.
- Recording stops by itself when less than 5 GB of disk space is left.
- If a picture is black, set the game to borderless mode. Rotated monitors cannot be recorded yet.
- On older versions of Windows 10 a video may have no sound.

Closing the window keeps the app in the tray. The tray icon is yellow when a controller is ready, grey when there is none, and red while recording. Right-click it to exit.

## Privacy and anti-cheat

- The app has no networking code, so nothing is sent anywhere.
- It reads controllers only. It does not read the keyboard, send fake input, or open, read or change a game's process or files.
- Pictures come from the Windows desktop, the same way as Print Screen.
- That keeps the risk low, but **there is no guarantee about any anti-cheat system**. Check the rules of your game.

## Build from source

Run `build.cmd`. It uses the C# compiler included with Windows, runs the tests, and writes `build\ControllerScreenshot.exe`.

## Uninstall

Turn off **Start with Windows**, exit from the tray icon, then delete the exe and the folder `%APPDATA%\ControllerScreenshot`.

## License

[MIT](LICENSE)
