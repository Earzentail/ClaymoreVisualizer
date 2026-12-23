# Claymore Visualizer Mod
Simple mod which visualizes the trigger areas of claymore mines in SPT as half-transparent red boxes.  
Made it for myself to practice passing the Lighthouse bridge and farm Zryachiy, wanted to share it in case anyone needs it.  
It is made with Claude because I have no coding experience, but it works without any issues with my other 80 mods and the code doesn't seem sus. You are free to look at the source code and improve it if you want.  

<img width="1920" height="1080" alt="Screenshot 2026-12-23 15-02-25" src="https://github.com/user-attachments/assets/e9ceaffa-29d3-491f-b4d3-e9a5d6b5c7b8" />


## How it works
Once you load into the raid it waits 5 seconds and does a single scan for the mines on the map. For each mine it finds the trigger colliders and draws a half-transparent red box that matches each one exactly (position, rotation and size).  
The boxes are attached to the mines themselves, so they disappear with the raid end and cost almost nothing. If a mine explodes, the box disappears too.  
Press F8 to toggle the mod ON and OFF, also displaying a notification at the top of the screen. Every time you re-enable it - it runs another scan.  

<img width="1920" height="1080" alt="Screenshot 2026-12-23 15-10-46" src="https://github.com/user-attachments/assets/95150c45-881e-4e57-9708-543f51d1a908" />

## Config
Bepinex config lets you:
- Enable/Disable mod manually
- Set the toggle hotkey
- Set to see the boxes through walls
- Set a different box color
- Turn on debug log
If "Enabled" is false in the config at game/raid start, the mod does nothing until you switch it on. The toggle key still works of course.  
My config looks like that thanks to the [Better BepInEx mod](https://sp-mod.com/mod/3207/better-bepinex).

<img width="1775" height="1128" alt="Screenshot 2026-12-23 18-20-44" src="https://github.com/user-attachments/assets/969f171a-1014-4bd6-9eee-5f8599305e0c" />

## Gallery

<img width="1920" height="1080" alt="Screenshot 2026-12-23 14-51-32" src="https://github.com/user-attachments/assets/4c2ed8e6-9bbf-4b18-93b6-1dd6ff1b3d13" />

<img width="1920" height="1080" alt="Screenshot 2026-12-23 14-53-51" src="https://github.com/user-attachments/assets/b0bfabc6-b2df-4281-9f04-55efa44a6ce2" />

<img width="1920" height="1080" alt="Screenshot 2026-12-23 15-21-23" src="https://github.com/user-attachments/assets/fd9bd718-1c6d-4aca-b7fe-582e75d5d537" />

<img width="1920" height="1080" alt="Screenshot 2026-12-23 15-22-18" src="https://github.com/user-attachments/assets/5294933c-20bd-4f2b-80df-ac8e322facaf" />

<img width="1920" height="1080" alt="Screenshot 2026-12-23 15-22-02" src="https://github.com/user-attachments/assets/e139e6e8-dbb4-4532-ba9f-b815190183e0" />

## Installation
Install the mod by dragging the first folder in the zip into your SPT install directory.
