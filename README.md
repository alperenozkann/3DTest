# 3DTest - Third-Person Scout Prototype

A small third-person prototype made with Unity 6 (URP). You play a hooded scout in a forest clearing: explore the ruins and the cottage, climb, bring firewood back to a dying hearth, and practise with the sword on a spinning training dummy.

*Work in progress. The in-game text is in Turkish.*

## Screenshots

| | |
|---|---|
| ![Exploring the clearing](Docs/Screenshots/gameplay.jpg) | ![The scout](Docs/Screenshots/character.jpg) |
| ![Sword attack](Docs/Screenshots/sword_attack.jpg) | ![Parrying the training dummy](Docs/Screenshots/parry.jpg) |
| ![Quest completed](Docs/Screenshots/quest.jpg) | ![Ruins and cottage](Docs/Screenshots/exploration.jpg) |

## Key Features

- **Movement:** walk, run, crouch, roll and jump. Jumps adapt to the distance, and the scout leans into slopes.
- **Climbing:** grab ledges, move sideways, pull up or let go, and climb steep rock with hands and feet.
- **Sword combat:** draw and sheathe, a three-hit combo and a parry. The training dummy spins and hits back.
- **Quest:** pick up the firewood, carry it and throw it into the fireplace.
- **Character:** realistic scout with a simulated cape and skirt, and a hood that can be taken off.
- **World:** forest, pond, stone ruins and a cottage you can enter.

## Controls

| Key | Action |
|---|---|
| W A S D / Mouse | Move / look around |
| Shift | Run |
| Space | Jump, or climb when facing a wall |
| Q | Roll |
| C | Crouch / stand up |
| H | Hood on / off |
| E / G | Pick up or use / put down |
| 1 | Draw / sheathe the sword |
| Left click / Right click | Attack / parry |
| Mouse wheel | Zoom |
| R | Back to the start |
| F1 / Esc | Show or hide the help / release the mouse |

## Tech Stack

- **Engine:** Unity 6 (6000.7.0f1), Universal Render Pipeline
- **Language:** C# (Input System; Burst and Jobs for the cloth)
- **3D Modeling:** Blender
- **Version Control:** Git

## Getting Started

1. Install Unity **6000.7.0f1** with Unity Hub.
2. Clone this repository and open the folder in Unity Hub.
3. Open `Assets/Scenes/TestArea.unity` and press Play.

## Credits

- Environment textures and models: [Poly Haven](https://polyhaven.com) (CC0)
- Sword animations: [Mesh2Motion](https://github.com/scottpetrovic/mesh2motion-app) (CC0)