using UnityEngine;

/// <summary>
/// One drawn person: the walk in 16 directions, standing and small gestures in 8, all pre-rendered under the game
/// camera. Directions go counter-clockwise on the island's ground from "down-right on screen"; WalkCycle picks them.
/// </summary>
[CreateAssetMenu(menuName = "Paradise Tycoon/Person Look", fileName = "PersonLook")]
public class PersonLook : ScriptableObject
{
    [System.Serializable]
    public class Clip
    {
        public string name;
        [Tooltip("Počet smerov dookola.")]
        public int directions = 8;
        [Tooltip("Snímky tela, smer za smerom (smer 0 celý, potom smer 1 ...).")]
        public Sprite[] body;
        [Tooltip("Snímky tieňa v rovnakom poradí; jeden na smer = tieň sa v tomto pohybe nemení.")]
        public Sprite[] shadow;
        [Tooltip("Poradie snímok pri prehrávaní; prázdne = po poradí dookola.")]
        public int[] order;
        public float framesPerSecond = 12f;

        public int Frames => directions > 0 && body != null ? body.Length / directions : 0;
        public int Length => order != null && order.Length > 0 ? order.Length : Frames;

        public Sprite Body(int direction, int step) => body[direction * Frames + Frame(step)];

        public Sprite Shadow(int direction, int step)
        {
            int perDirection = directions > 0 && shadow != null ? shadow.Length / directions : 0;
            return perDirection == 0 ? null : shadow[direction * perDirection + (perDirection == 1 ? 0 : Frame(step))];
        }

        private int Frame(int step) => order != null && order.Length > 0 ? order[step % order.Length] : step % Frames;
    }

    [Tooltip("Koľko políčok ostrova prejde za jeden cyklus chôdze (dva kroky). Podľa toho sa hýbu nohy.")]
    [Min(0.05f)] public float stride = 0.727f;
    [Tooltip("Chôdza; snímka 0 a polovica cyklu = nohy pri sebe.")]
    public Clip walk;
    [Tooltip("Státie s dýchaním; snímkou 0 začína aj končí každé gesto.")]
    public Clip idle;
    [Tooltip("Gestá pri státí; tieň si berú zo státia.")]
    public Clip[] gestures;
}
