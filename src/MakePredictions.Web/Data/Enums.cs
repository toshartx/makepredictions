namespace MakePredictions.Web.Data;

public enum UserRole
{
    Player,
    Admin
}

public enum StageType
{
    SingleStage,
    TwoStage
}

public enum GroupFormat
{
    RoundRobin,
    DoubleElimination
}

public enum TournamentFormat
{
    SingleElimination,
    DoubleElimination
}

public enum TournamentStatus
{
    Planned,
    Ongoing,
    Finished
}

public enum BracketSide
{
    Upper,
    Lower,
    GrandFinal
}

public enum MatchSlot
{
    A,
    B
}

public enum MatchStatus
{
    Pending,
    Ready,
    Completed,
    Cancelled
}

public enum PredictionStatus
{
    Active,
    Reset,
    Scored
}

public enum RewardRequestStatus
{
    Requested,
    Issued,
    Rejected
}

public enum PointReason
{
    PredictionBase,
    PredictionCorrect,
    StreamView,
    QuizCorrect,
    StreamButton,
    AdminAdjustment,
    SeedBonus
}
