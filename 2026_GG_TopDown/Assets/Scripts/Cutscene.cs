using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using TMPro;
public class Cutscene : MonoBehaviour
{
    public DialogueLine[] lines;
    public Image picture;
    public TMP_Text nameText;
    public TMP_Text bodyText;
    public string nextScene;
    [SerializeField, Min(0)] private float secondsPerLine;
    private float advanceAt;
    private bool finished;
    private int index = 0;
    void Start()
    {
        Time.timeScale = 1f;
        Show();
    }
    void Update()
    {
        if (finished) return;
        var keyboard = Keyboard.current;
        bool pressed = keyboard != null && (keyboard.eKey.wasPressedThisFrame
            || keyboard.enterKey.wasPressedThisFrame);
        if (!pressed && (secondsPerLine <= 0 || Time.unscaledTime < advanceAt)) return;

        if (index + 1 < lines.Length)
        {
            index++;
            Show();
            return;
        }

        finished = true;
        if (Application.CanStreamedLevelBeLoaded(nextScene))
        {
            SceneManager.LoadScene(nextScene);
            return;
        }

#if UNITY_EDITOR
        var path = $"Assets/Scenes/{nextScene}.unity";
        if (UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(path))
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path,
                new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        Debug.LogError($"'{nextScene}' 씬을 불러올 수 없습니다. Build Profiles의 Scene List를 확인하세요.", this);
    }
    void Show()
    {
        advanceAt = Time.unscaledTime + secondsPerLine;
        nameText.text = lines[index].speaker;
        bodyText.text = lines[index].text;
        if (lines[index].portrait != null)
        {
            picture.sprite = lines[index].portrait;
        }
    }
}
