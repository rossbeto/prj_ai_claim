namespace ClaimsAssist.Domain.Policies;

public enum Product
{
    Motor,
    Home,
    Travel,
}

/// <summary>The kinds of loss a claim can be about. <see cref="Other"/> when nothing fits.</summary>
public enum LossType
{
    MotorCollision,
    MotorTheft,
    MotorWindscreen,
    PropertyWater,
    PropertyFire,
    PropertyTheft,
    TravelBaggage,
    TravelMedical,
    TravelCancellation,
    Other,
}

public enum PolicyStatus
{
    Active,
    Cancelled,
}
