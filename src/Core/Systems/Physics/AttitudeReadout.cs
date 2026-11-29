using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Systems.Physics;

/// <summary>
/// Приборные углы ориентации: крен, тангаж и курс — из кватерниона и опорного «низа».
/// </summary>
/// <remarks>
/// <para>
/// Нужны для авиагоризонта в кокпите: пилот читает углы, а не кватернион. Опорное направление
/// «вниз» задаётся вызывающим кодом — в космосе это обычно направление на звезду или на тело,
/// вокруг которого идёт манёвр.
/// </para>
/// <para>
/// Курс (bearing) считается в плоскости, перпендикулярной опорному «низу», и отсчитывается
/// от опорного «севера». Без опорного севера возвращается 0.
/// </para>
/// </remarks>
public readonly record struct AttitudeReadout(double RollRadians, double PitchRadians, double BearingRadians)
{
    /// <summary>Крен в градусах, −180..180.</summary>
    public double RollDegrees => RollRadians * (180.0 / Math.PI);

    /// <summary>Тангаж в градусах, −90..90.</summary>
    public double PitchDegrees => PitchRadians * (180.0 / Math.PI);

    /// <summary>Курс в градусах, 0..360.</summary>
    public double BearingDegrees
    {
        get
        {
            double degrees = BearingRadians * (180.0 / Math.PI);
            return degrees < 0.0 ? degrees + 360.0 : degrees;
        }
    }

    /// <summary>
    /// Считает приборные углы по ориентации корабля.
    /// </summary>
    /// <param name="orientation">Ориентация корабля.</param>
    /// <param name="down">Опорное направление «вниз» в мировых осях (нормализуется).</param>
    /// <param name="north">Опорное направление «север» в мировых осях; проецируется на плоскость горизонта.</param>
    public static AttitudeReadout FromOrientation(Quaternion orientation, Vector3D down, Vector3D north)
    {
        Vector3D shipRight = orientation.Rotate(ShipAxes.Right);
        Vector3D shipUp = orientation.Rotate(ShipAxes.Up);
        Vector3D shipForward = orientation.Rotate(ShipAxes.Forward);

        Vector3D downAxis = down.Normalized();
        if (downAxis.Length < 1e-9)
        {
            downAxis = shipUp * -1.0;
        }

        // «Горизонт»: проекция носа и правого крыла на плоскость, перпендикулярную «низу».
        Vector3D forwardHorizontal = shipForward - (downAxis * Vector3D.Dot(shipForward, downAxis));
        Vector3D rightHorizontal = shipRight - (downAxis * Vector3D.Dot(shipRight, downAxis));

        // Тангаж: угол между носом и горизонтом. Положительный — нос вверх.
        double forwardLength = forwardHorizontal.Length;
        double pitch = forwardLength > 1e-9
            ? Math.Atan2(-Vector3D.Dot(shipForward, downAxis), forwardLength)
            : Math.CopySign(Math.PI * 0.5, -Vector3D.Dot(shipForward, downAxis));

        // Крен: насколько правое крыло ушло вниз относительно горизонта.
        double rightLength = rightHorizontal.Length;
        double roll = rightLength > 1e-9
            ? Math.Atan2(-Vector3D.Dot(shipRight, downAxis), rightLength)
            : 0.0;

        // Курс: угол горизонтальной проекции носа относительно опорного севера.
        double bearing = 0.0;
        Vector3D northAxis = north - (downAxis * Vector3D.Dot(north, downAxis));
        if (northAxis.Length > 1e-9 && forwardLength > 1e-9)
        {
            northAxis = northAxis.Normalized();
            Vector3D eastAxis = Vector3D.Cross(downAxis, northAxis);
            bearing = Math.Atan2(
                Vector3D.Dot(forwardHorizontal, eastAxis),
                Vector3D.Dot(forwardHorizontal, northAxis));
        }

        return new AttitudeReadout(roll, pitch, bearing);
    }
}
