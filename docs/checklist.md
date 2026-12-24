# Ultimate 2 Lab 0.4.0 setup checklist

Open Checklist in Lab to tick these steps as you go. Close the checklist to use Lab's controls. Your ticks last until you quit Lab. They never authorize a write.

## Before you start

I tested one Ultimate 2 Wireless for PC with its included 2.4 GHz receiver. Pick only the changes you need.

- [ ] Extract the Windows x64 ZIP. Open Ultimate2Lab.exe. For measurements only, stay on the dashboard. Record 40 s saves a baseline.
- [ ] Just want PL, PR, L4 and R4? On stock firmware, unplug the cable, set 2.4G, then hold B and press Home from fully off. Bind them in Steam. Stop here.
- [ ] Choose Controller to change the startup buttons. Choose Receiver and Steam for finer sticks in Steam. Skip Restore unless you want to undo a change.
- [ ] If you want fine sticks in Steam, click Steam first. If it says Unsupported build, stop before flashing the receiver for this purpose.
- [ ] Close 8BitDo software. Use stable power, keep Windows awake and disconnect other 8BitDo devices. Work on one part at a time.
- [ ] Keep the original .u2backup files in Lab's Backups folder. Copy each to separate storage. The cards show the last saved backups until you run a fresh check.

A failed write can brick either device. If a write stops, leave USB connected. Do not restart, retry or delete a pending marker. Keep the error and maintenance log.

## Controller

Optional. Swaps Home and B + Home on 2.4G. Skip this tab to keep the stock shortcuts.

- [ ] Unplug the receiver completely. Connect the controller directly by USB without holding any buttons. Open Firmware and choose Controller.
- [ ] Tick the cable box. Click Check and back up. Wait for both reads and “Backup verified”. Expect 1.10 / Stock. If already modified, skip the install.
- [ ] Click Open backups. Copy the new stock file somewhere safe. Leave the original in place. Use Verify file to check your copy.
- [ ] Click Test restart. Confirm Test restart in the dialog. Leave USB connected. Wait for Restart verified. This checks update mode without writing.
- [ ] Click Review install. Check Controller, 1.10 and the stock backup. Type INSTALL CONTROLLER. Only click Install patch when ready to write.
- [ ] Keep USB connected until Lab says Verified 128 KiB after restart. Lab checks each sector and the full lower image before and after restart.
- [ ] Tick the cable box again. Click Check and back up again. Look for Modified · startup. Keep both backups. Stop here for this part.

The second backup refreshes the card. If any check fails, stop even if the version matches.

## Receiver

This adds fine stick data to wireless HID. Standard 8-bit fields remain available. The USB report rate stays the same.

- [ ] Unplug the controller cable. Take the controller off the dock and power it off. Plug in only the receiver. In Firmware choose Receiver. Keep the controller off.
- [ ] Tick the setup box. Click Check and back up. Wait for both reads and “Backup verified”. Expect 1.06 / Stock. If already modified, skip the install.
- [ ] Click Open backups. Copy the new receiver stock file somewhere safe. Keep the original in place. It is separate from the controller backup.
- [ ] Click Test restart, then confirm Test restart. Wait for Restart verified. This checks the receiver in normal mode, update mode and normal mode again.
- [ ] Click Review install. Check Receiver, 1.06 and the stock backup. Type INSTALL RECEIVER. Click Install patch to start the write.
- [ ] Keep the receiver plugged in and the controller off until Lab says Verified 128 KiB after restart. The receiver can take longer than the controller.
- [ ] Tick the setup box again. Click Check and back up again. Look for Modified · fine HID. Keep both backups. You can now leave Firmware.

If a write stops, keep the receiver plugged in. Do not restart or retry. Save the error and log.

## Steam

Optional for finer sticks through Steam Input. Lab checks the exact SDL3.dll file. The version number by itself cannot establish compatibility.

- [ ] Return to the dashboard. Click Steam. Confirm the folder contains steam.exe and SDL3.dll. Use Choose folder if needed.
- [ ] Check the reader status. Stock · Supported can be patched. Modified · Fine HID reader is already patched. Leave an Unsupported build alone.
- [ ] Save your work. Close games and Steam apps, including tray apps. Exit Steam completely. Click Check again and wait for Closed.
- [ ] Click Review patch. Check the path and warning. Tick the acknowledgement. Click Install reader patch. Lab saves and verifies the original first.
- [ ] Wait for Patched reader verified. Reopen Steam. Click Check again in Lab. Look for Running and Modified · Fine HID reader.
- [ ] Recheck after Steam updates. Lab never reapplies a patch automatically. You can close Lab when playing.

This experimental change invalidates Valve's signature on SDL3.dll. Steam may reject or replace it. If replacement verification fails, keep Steam closed and save the error.

## Test input

Leave the receiver plugged in. Unplug the controller cable. Take the controller off the dock and set the rear switch to 2.4G. Disconnect other controllers for this test.

- [ ] Turn the controller fully off. For HID, tap Home with the startup patch or hold B and press Home on stock firmware.
- [ ] On the dashboard, click Refresh if needed. Look for Wireless HID and 2DC8:6012. XInput uses 2DC8:310B and can also appear over USB.
- [ ] With the receiver patch, look for Fine HID 16-bit + 8-bit. A stock receiver shows Standard 8-bit HID. An 8-bit fallback needs investigation.
- [ ] Click Record 40 s. Follow the prompts. Move both sticks, squeeze both triggers and press PL, PR, L4 and R4 separately. Open results to see the summary.
- [ ] In Steam, enable Steam Input for the game. Bind the four extra buttons separately. Check steering, camera, triggers and each binding in the game.
- [ ] To check XInput, power off, then use B + Home with the startup patch or Home on stock. Return to HID for the extra buttons and fine reports.

Lab measures receiver output. A high report rate alone cannot confirm fresh input or what a game sees. The separate Steam diagnostic measures what a Steam-launched app receives.

## Restore

Optional. Firmware restore requires a working device and its original stock backup.

- [ ] For Steam, exit games, Steam apps and Steam. Open Steam in Lab. Check the path and Closed status. Choose Review restore only for a recognized patch.
- [ ] Tick the acknowledgement. Click Restore stock reader. Wait for verification. Reopen Steam and check again. Never replace an unknown DLL with an older one.
- [ ] For the controller, unplug the receiver and connect by USB. For the receiver, unplug the controller cable, turn it off and plug in only the receiver.
- [ ] Open Firmware. Select the connected part, tick the setup box and click Check and back up. If Stock is verified, stop for that part.
- [ ] For a recognized modification, run Test restart and confirm. Wait for Restart verified. Choose Review restore. Confirm the part and original backup.
- [ ] Type RESTORE CONTROLLER or RESTORE RECEIVER as shown. Click Restore stock. Keep USB connected until Lab verifies the restart.
- [ ] Tick the setup box and run Check and back up once more. Confirm Stock. Repeat for the other part only if needed. On stock, use B + Home for HID.

If a write fails, leave USB connected. Do not retry. Save the error and log.
