namespace MakePredictions.Web.Data;

public static class PointKeys
{
    public const string BasePrediction = "base_prediction";
    public const string StreamView = "stream_view";
    public const string QuizCorrect = "quiz_correct";
    public const string StreamButton = "stream_button";

    public static readonly IReadOnlyList<(string Key, int DefaultValue, string Ru, string En)> Defaults =
    [
        (BasePrediction, 20, "Базовые очки за подтверждённый прогноз", "Base points for a confirmed prediction"),
        (StreamView, 10, "Очки за просмотр трансляции (один раз за стрим)", "Points for watching a stream (once per stream)"),
        (QuizCorrect, 5, "Очки за верный ответ в квизе", "Points for a correct quiz answer"),
        (StreamButton, 3, "Очки за кнопку дополнительных очков", "Points for a bonus-points button")
    ];
}
