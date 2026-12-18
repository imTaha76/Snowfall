# Snowfall

A click-through snow overlay for Windows 10 and 11. Snow builds up on exposed window edges and horizontal taskbars.

[Download Snowfall.exe](https://github.com/imTaha76/Snowfall/releases/latest/download/Snowfall.exe) · [Releases](https://github.com/imTaha76/Snowfall/releases) · [MIT license](LICENSE)

![Snowfall on a staged desktop](assets/demo.gif)

## Try it

1. Exit any older Snowfall instance from the notification area. Download and run Snowfall.exe from Releases. No installer is required.
2. Right-click the blue snowflake in the notification area and choose Snowfall > Heavy.
3. Leave space above a restored window and let snow collect. Drag the title bar quickly left, right and left again to shake the snow loose. Windows may also trigger its own title bar shake gesture.
4. Minimize or close the window to see the entire visible snowbank fall. Fast drags shed smaller amounts. Move the pointer through falling flakes to push them aside.

The tray menu controls intensity, cursor breeze, avalanches, window collection and taskbar collection. Turning off window collection disables all accumulation. Pause hides the effect. Clear snow removes piles and loose fragments. Settings reset on exit.

## Build

Run build.cmd on 64-bit Windows with the .NET Framework 4.x compiler. Run Snowfall.exe --test for a two-second startup, accumulation and shake physics test. Exit code 0 indicates success. The executable is unsigned and ignored by Git. The GitHub source ZIP does not include the executable.

## Performance

One Windows desktop run at 1920 x 1080 with 12 logical processors and default Steady snowfall. After a 5-second warmup, 30 samples were taken roughly one second apart without screen recording.

| Snowfall process | Result |
| --- | ---: |
| Mean CPU usage across all logical processors | 2.54% |
| Mean working set | 125.4 MiB |
| Peak sampled working set | 125.6 MiB |

CPU is process CPU time divided by elapsed time and logical processor count. These figures exclude the desktop compositor. Results vary with hardware, display layout and snowfall intensity.

## Limitations

Maximized windows at the top of the display have no space for snow. Window bounds are rectangular. Mixed monitor scaling and custom taskbars can affect alignment. Restart after changing monitor layout. Loose snow fragments fall through windows and disappear.


