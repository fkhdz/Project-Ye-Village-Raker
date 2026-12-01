using UnityEngine;

// Menentukan tokoh pembicara pada baris dialog cerita.
public enum DialogueSpeaker
{
    KepalaDesa,
    TetuaDesa
}

// Menyimpan satu baris dialog beserta pembicara dan isi kalimatnya.
[System.Serializable]
public struct DialogueLine
{
    public DialogueSpeaker speaker;
    [TextArea(2, 8)] public string text;
}
