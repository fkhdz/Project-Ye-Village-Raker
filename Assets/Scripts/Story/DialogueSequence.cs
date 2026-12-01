using UnityEngine;

// Menyimpan data daftar baris percakapan untuk satu adegan dialog cerita.
[CreateAssetMenu(fileName = "DialogueSequence", menuName = "Ye Village/Dialogue Sequence")]
public class DialogueSequence : ScriptableObject
{
    public string sequenceId;
    public DialogueLine[] lines;
}
