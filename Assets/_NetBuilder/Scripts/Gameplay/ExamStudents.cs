using NetBuilder.Game;
using NetBuilder.UI;
using UnityEngine;

namespace NetBuilder.Gameplay
{
    /// <summary>
    /// Siswa yang duduk mengerjakan ANBK di kursi semua lab (dibuat LevelSystemInstaller). Muncul setelah semua ruangan pulih,
    /// begitu pemain keluar dari ruangan terakhir atau epilog diputar, supaya tidak tiba-tiba muncul di depan pemain.
    /// </summary>
    public class ExamStudents : MonoBehaviour
    {
        [SerializeField] GameObject content;

        void Update()
        {
            bool show = GameProgress.AllCompleted && (content.activeSelf || StoryPlayer.IsPlaying || !Building.PlayerInLab);
            if (show != content.activeSelf) content.SetActive(show);
        }
    }
}
