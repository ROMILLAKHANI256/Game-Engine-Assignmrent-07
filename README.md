# Assignment-07

## New Movements Implemented
In this version of the game, I added **running and jumping mechanics** to the character. The player can hold the **Shift key** while moving left or right to run faster, and press **Space** to jump. Each movement has its own sound effect: running plays a looping footstep sound, jumping plays a single jump sound, and background music plays continuously. To hear these sounds, **OpenAL must be installed** on your system. These new movements enhance the interactivity and responsiveness of the character within the game world.

## State Machine and Camera
The character uses a **state machine** to manage animations and sounds. The states include `Idle`, `Walk`, `Run`, and `Jump`. Each frame, the state machine checks the player input and movement:  
- If in the air → `Jump` state.  
- If moving horizontally → `Walk` or `Run` depending on whether Shift is held.  
- If no input → `Idle`.  

Animations are updated based on a timer, and sounds are synchronized to each state. Additionally, a **2D camera** follows the character smoothly, keeping the player centered in the viewport and providing a dynamic view of the game world.
