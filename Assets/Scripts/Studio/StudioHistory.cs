using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Undo / redo for the whole studio. Instead of every control reporting its changes, the studio
// is snapshotted a few times a second; when the snapshot has changed and the mouse is released,
// the old one goes on the undo stack. Cmd/Ctrl+Z undoes, Cmd/Ctrl+Shift+Z (or Ctrl+Y) redoes.
[DefaultExecutionOrder(120)]
public class StudioHistory : MonoBehaviour
{
    public static StudioHistory Instance { get; private set; }

    public int maxSteps = 60;
    [Tooltip("Seconds between snapshots.")]
    public float interval = 0.2f;

    readonly List<string> undo = new List<string>();
    readonly List<string> redo = new List<string>();
    string current;
    string initial;
    float nextCheck;
    int settle; // polls after an undo during which changes are absorbed, not recorded
    bool ready;

    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    /// <summary>Raised when the undo / redo stacks change.</summary>
    public event Action Changed;

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }

    IEnumerator Start()
    {
        // Let every manager finish its own start-up (default key light, first pose...)
        yield return null;
        yield return null;
        initial = current = StudioState.Capture().ToJson();
        ready = true;
        Changed?.Invoke();
    }

    /// <summary>The studio as it was when the workspace opened.</summary>
    public StudioState Initial => initial != null ? StudioState.FromJson(initial) : null;

    void Update()
    {
        if (!ready) return;
        HandleShortcuts();

        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + interval;
        if (Busy()) return;

        string now = StudioState.Capture().ToJson();
        if (now == current) { if (settle > 0) settle--; return; }
        if (settle > 0) { current = now; settle--; return; }

        undo.Add(current);
        if (undo.Count > maxSteps) undo.RemoveAt(0);
        redo.Clear();
        current = now;
        Changed?.Invoke();
    }

    // Wait until a drag or slider move is finished, so one drag is one undo step
    bool Busy()
    {
        if (Input.GetMouseButton(0) || Input.GetMouseButton(1)) return true;
        if (UIKit.TypingInField()) return true;
        if (CameraParameterController.KeyMoving) return true; // camera keys, pad or mouse wheel
        return false;
    }

    void HandleShortcuts()
    {
        if (UIKit.TypingInField() || ConfirmDialog.IsOpen) return;
        bool cmd = Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand) ||
                   Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        if (!cmd) return;
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (Input.GetKeyDown(KeyCode.Z)) { if (shift) Redo(); else Undo(); }
        else if (Input.GetKeyDown(KeyCode.Y)) Redo();
    }

    public void Undo()
    {
        if (!ready) return;
        Commit(); // a change not recorded yet becomes undoable first
        if (undo.Count == 0) { Toast.Show("Nothing to undo"); return; }
        redo.Add(current);
        current = undo[undo.Count - 1];
        undo.RemoveAt(undo.Count - 1);
        Restore(current);
        Toast.Show("Undo");
    }

    public void Redo()
    {
        if (!ready) return;
        if (redo.Count == 0) { Toast.Show("Nothing to redo"); return; }
        undo.Add(current);
        current = redo[redo.Count - 1];
        redo.RemoveAt(redo.Count - 1);
        Restore(current);
        Toast.Show("Redo");
    }

    void Commit()
    {
        string now = StudioState.Capture().ToJson();
        if (now == current) return;
        undo.Add(current);
        redo.Clear();
        current = now;
    }

    void Restore(string json)
    {
        StudioState.FromJson(json).Apply();
        // Some values settle a frame later (rounding, auto-aim); don't record those as new steps
        settle = 3;
        nextCheck = Time.unscaledTime + interval;
        Changed?.Invoke();
    }

    /// <summary>Forget the history and start from the studio as it is now (e.g. a lesson just set it up).</summary>
    public void Rebase()
    {
        if (!ready) return;
        undo.Clear();
        redo.Clear();
        current = StudioState.Capture().ToJson();
        settle = 3;
        Changed?.Invoke();
    }

    /// <summary>Back to the starting studio, for some or all parts. Undoable.</summary>
    public void ResetToInitial(StudioState.Parts parts)
    {
        if (!ready || initial == null) return;
        Commit();
        StudioState.FromJson(initial).Apply(parts);
        settle = 0; // the reset itself is a new step
        nextCheck = 0f;
    }
}
