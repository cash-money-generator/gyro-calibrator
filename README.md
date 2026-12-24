# Gyro Calibrator

Finds the **Dots per 360** value Steam Input needs for a game's gyro.

<img src="screenshot.png" alt="Gyro Calibrator window showing the dots per 360 value, hotkeys and spin settings" width="400">

**[Download for Windows](https://github.com/cash-money-generator/gyro-calibrator/releases/latest)**

If you downloaded the source, double-click `build.cmd` first to create `GyroCalibrator.exe`. It uses the compiler that comes with Windows.

1. Open `GyroCalibrator.exe`, then your game. Use windowed or borderless mode if you want to see the app on top.
2. Set the in-game sensitivity you plan to keep. Don't zoom or aim down sights.
3. Aim at something easy to recognise, keep the controller still, and press **F6**. The camera makes one turn.
4. Did it make exactly one full turn, ending where it started?
   - **F7** too little: it stopped short
   - **F8** too much: it went past
   - **F9** perfect
   - **F10** undoes the last answer
5. Line the camera up with your landmark again yourself, then press F6 for the next spin. Or tick **Auto rewind** and the app turns it back after each answer.
6. When it says Done, enter the number as Dots per 360 in the game's Steam gyro settings.

**Turns per spin** starts at 1. For extra precision, finish with 1, then raise it to 5 or 10 and press F6 again. Raising it too early can make a big miss look like a small one.

## Phone page (Steam Deck and others)

**https://cash-money-generator.github.io/gyro-calibrator/**

For when Steam makes the spin. Temporarily bind a button to Camera 360 rotation, enter the number from the page as Dots per 360, press the button, and tell the page how it landed. It gives you the next number to try. Progress is saved on your phone.

## If something is off

- **Camera doesn't move:** the game may be running as administrator (run this app the same way), or it may ignore the mouse while a controller is active.
- **Results change every time:** turn off mouse acceleration and smoothing in the game, or move the speed slider towards slow.
- **Online games:** this sends simulated mouse movement, which anti-cheat may dislike. Calibrate offline or in single-player.

Changing the in-game sensitivity or FOV-scaled sensitivity means calibrating again.

`build.cmd` rebuilds the app. `GyroCalibrator.exe --selftest` runs its checks (briefly moves the mouse).
