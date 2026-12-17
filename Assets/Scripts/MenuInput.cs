using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Menu keys read per player, with the same device split the fighters use
// (PlayerInputDeviceRouter):
// - Player 1: W/A up, S/D down on the keyboard, plus Player 1's controller.
// - Player 2: Up/Left arrow up, Down/Right arrow down, plus Player 2's controller.
// - Controller: d-pad or left stick to move, bottom button to choose,
//   right button to go back, Start/Options to open or close the pause menu.
// - Choose / go back: Player 1 with C / V, Player 2 with the left / right mouse
//   button (the same buttons they attack with), each only while that player
//   plays on the keyboard and mouse.
// A player with their own controller uses only that controller, so their
// keyboard keys don't count. Enter and Escape always work in menus: they act
// for whoever holds the menu (see SharedKeyboardSlot).
// The mouse is never a pointer: only its two buttons count, as Player 2's keys.
public static class MenuInput
{
    public static bool UsesKeyboard(Player.PlayerSlot slot)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return false;

        foreach (InputDevice device in PlayerInputDeviceRouter.GetDevicesForPlayer(slot))
        {
            if (device == keyboard)
                return true;
        }

        return false;
    }

    public static bool UpPressed(Player.PlayerSlot slot)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && UsesKeyboard(slot))
        {
            if (slot == Player.PlayerSlot.Player1)
            {
                if (keyboard.wKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
                    return true;
            }
            else if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame)
            {
                return true;
            }
        }

        return AnyGamepadPressed(slot, g => g.dpad.up)
            || AnyGamepadPressed(slot, g => g.leftStick.up)
            || AnyGamepadPressed(slot, g => g.dpad.left)
            || AnyGamepadPressed(slot, g => g.leftStick.left);
    }

    public static bool DownPressed(Player.PlayerSlot slot)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && UsesKeyboard(slot))
        {
            if (slot == Player.PlayerSlot.Player1)
            {
                if (keyboard.sKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
                    return true;
            }
            else if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
            {
                return true;
            }
        }

        return AnyGamepadPressed(slot, g => g.dpad.down)
            || AnyGamepadPressed(slot, g => g.leftStick.down)
            || AnyGamepadPressed(slot, g => g.dpad.right)
            || AnyGamepadPressed(slot, g => g.leftStick.right);
    }

    public static bool UsesMouse(Player.PlayerSlot slot)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return false;

        foreach (InputDevice device in PlayerInputDeviceRouter.GetDevicesForPlayer(slot))
        {
            if (device == mouse)
                return true;
        }

        return false;
    }

    // The player's own choose button: C for Player 1, left click for Player 2,
    // or the controller's bottom button.
    public static bool ConfirmPressed(Player.PlayerSlot slot)
    {
        if (slot == Player.PlayerSlot.Player1)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && UsesKeyboard(slot) && keyboard.cKey.wasPressedThisFrame)
                return true;
        }
        else if (UsesMouse(slot) && Mouse.current.leftButton.wasPressedThisFrame)
        {
            return true;
        }

        return GamepadConfirmPressed(slot);
    }

    // The player's own back button: V for Player 1, right click for Player 2,
    // or the controller's right button.
    public static bool BackPressed(Player.PlayerSlot slot)
    {
        if (slot == Player.PlayerSlot.Player1)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && UsesKeyboard(slot) && keyboard.vKey.wasPressedThisFrame)
                return true;
        }
        else if (UsesMouse(slot) && Mouse.current.rightButton.wasPressedThisFrame)
        {
            return true;
        }

        return GamepadBackPressed(slot);
    }

    // Controller bottom button (A / Cross).
    public static bool GamepadConfirmPressed(Player.PlayerSlot slot)
    {
        return AnyGamepadPressed(slot, g => g.buttonSouth);
    }

    // Controller right button (B / Circle).
    public static bool GamepadBackPressed(Player.PlayerSlot slot)
    {
        return AnyGamepadPressed(slot, g => g.buttonEast);
    }

    // Controller Start / Options / Menu button.
    public static bool StartPressed(Player.PlayerSlot slot)
    {
        return AnyGamepadPressed(slot, g => g.startButton);
    }

    public static bool EnterPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
    }

    public static bool EscapePressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
    }

    // Who a shared keyboard key (Enter, Escape) counts for. Enter and Escape
    // always work: they act for the menu's owner, or, when nobody holds the
    // menu, for the keyboard player (Player 1 first), or Player 1 when both
    // play on controllers.
    public static Player.PlayerSlot? SharedKeyboardSlot(MenuPlayerLock playerLock)
    {
        if (playerLock != null && playerLock.HasOwner)
            return playerLock.Owner.Value;

        if (UsesKeyboard(Player.PlayerSlot.Player1))
            return Player.PlayerSlot.Player1;

        if (MenuPlayerLock.IsPlayerAllowed(Player.PlayerSlot.Player2) && UsesKeyboard(Player.PlayerSlot.Player2))
            return Player.PlayerSlot.Player2;

        return Player.PlayerSlot.Player1;
    }

    private static readonly List<Gamepad> gamepadBuffer = new List<Gamepad>();

    private static List<Gamepad> GamepadsFor(Player.PlayerSlot slot)
    {
        gamepadBuffer.Clear();

        foreach (InputDevice device in PlayerInputDeviceRouter.GetDevicesForPlayer(slot))
        {
            if (device is Gamepad gamepad)
                gamepadBuffer.Add(gamepad);
        }

        return gamepadBuffer;
    }

    private static bool AnyGamepadPressed(Player.PlayerSlot slot, System.Func<Gamepad, ButtonControl> getButton)
    {
        foreach (Gamepad gamepad in GamepadsFor(slot))
        {
            ButtonControl button = getButton(gamepad);
            if (button != null && button.wasPressedThisFrame)
                return true;
        }

        return false;
    }
}
