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
// Enter and Escape are on the shared keyboard, so they belong to whichever
// keyboard player holds the menu (see SharedKeyboardSlot).
// The mouse is never used.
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

    // Who a shared keyboard key (Enter, Escape) counts for: the menu's owner
    // if they play on the keyboard, otherwise the first allowed keyboard
    // player when nobody holds the menu. Null when the key shouldn't count.
    public static Player.PlayerSlot? SharedKeyboardSlot(MenuPlayerLock playerLock)
    {
        if (playerLock != null && playerLock.HasOwner)
        {
            Player.PlayerSlot owner = playerLock.Owner.Value;
            return UsesKeyboard(owner) ? owner : (Player.PlayerSlot?)null;
        }

        if (UsesKeyboard(Player.PlayerSlot.Player1))
            return Player.PlayerSlot.Player1;

        if (MenuPlayerLock.IsPlayerAllowed(Player.PlayerSlot.Player2) && UsesKeyboard(Player.PlayerSlot.Player2))
            return Player.PlayerSlot.Player2;

        return null;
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
