using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;

namespace bms_editer.Models;

public sealed partial class BmsWavItem : ObservableObject
{
    public string Key { get; set; } = string.Empty;

    private string _filePath = string.Empty;
    private bool _isMissing;

    // 재생에 쓰는 실제 경로. 적힌 자리에 파일이 없으면 하위 폴더에서 찾아 붙인 결과일 수 있다.
    public string FilePath
    {
        get => _filePath;
        set
        {
            _filePath = value ?? string.Empty;
            RefreshFileStatus();
        }
    }

    // 파일에 적혀 있던 경로 문자열 그대로. 저장할 때 되돌려 쓴다.
    // 새로 추가한 키음은 비어 있고, 그때는 FilePath 로 상대경로를 만든다.
    public string SourceText { get; set; } = string.Empty;

    // 적힌 자리에 파일이 없어서 같은 이름을 하위 폴더에서 찾아 붙였는지.
    // 그 추측 결과를 저장 파일에 박으면, 오래된 백업 폴더가 남아 있을 때
    // 차트가 그쪽을 가리키도록 조용히 바뀌어 버린다.
    public bool IsPathGuessed { get; set; }

    // 조건 블록(#IF 등) 갈래 안에서만 정의된 키음인지. 정의 줄은 BmsChart.PreservedLines 가 갈래 자리에 들고 있으므로
    // 저장할 때 블록 밖 #WAV 목록에 다시 쓰지 않는다(쓰면 다른 갈래에도 정의가 생긴다).
    public bool IsConditional { get; set; }

    public string FileName => Path.GetFileName(_filePath);

    // 매 UI 바인딩마다 동기 File.Exists() 를 부르지 않도록 FilePath 설정 시 1회 계산해 캐싱한다.
    public bool IsMissing => _isMissing;

    // 경로와, 부르는 쪽이 방금 확인한 존재 여부를 함께 넣는다. 차트를 열 때 파서가 폴더 목록으로
    // 이미 확인한 결과를 키음마다 File.Exists 로 다시 묻지 않으려고 둔다.
    internal void SetFilePath(string? path, bool exists)
    {
        _filePath = path ?? string.Empty;
        _isMissing = _filePath.Length > 0 && !exists;
    }

    public void RefreshFileStatus() =>
        _isMissing = !string.IsNullOrEmpty(_filePath) && !File.Exists(_filePath);

    // 고른 게임 프로파일에서 이 키음이 맡는 홀드 역할("▶ 홀드 시작" / "■ 홀드 끝"). 없으면 빈 문자열.
    //
    // 어떤 게임은 시작이 뒤 번호, 끝이 앞 번호다(00B=시작 / 00A=끝). 번호만 보고 고르면 뒤집어 찍는다.
    // 파일에 적힌 값이 아니라 화면용 파생 값이라, 프로파일이나 키음 목록이 바뀔 때 뷰모델이 다시 채운다.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRoleBadge))]
    [NotifyPropertyChangedFor(nameof(DisplayText))]
    private string _roleBadge = string.Empty;

    public bool HasRoleBadge => RoleBadge.Length > 0;

    public string StatusBadge => _isMissing ? " ⚠️ (파일 없음)" : (IsPathGuessed ? " 🔍 (추측된 경로)" : "");
    public string DisplayText => HasRoleBadge ? $"#{Key} [{RoleBadge}]: {FileName}{StatusBadge}" : $"#{Key}: {FileName}{StatusBadge}";
}
