namespace SixtarGateMod.Features;

/// <summary>
/// 판정바의 자리와 방향(순수 계산, 단위 테스트 대상). 세로·가로를 여기서만 가르고, 그리는 쪽은 "기준선에서 몇 픽셀"만 말한다.
/// 기준선에서 떨어진 거리는 양수(빠름)가 가로 막대에서는 오른쪽, 세로 막대에서는 위쪽이다.
/// </summary>
internal readonly record struct JudgmentBarFrame(float CenterX, float CenterY, float Width, float Height, bool Vertical, bool LabelOnLeft)
{
    private const float Long = 300f, Short = 24f, EdgeMargin = 60f;
    private const float LabelWidth = 260f, LabelHeight = 24f;

    public static JudgmentBarFrame Place(float screenWidth, float screenHeight, bool vertical, bool left, bool right)
    {
        float width = vertical ? Short : Long, height = vertical ? Long : Short;
        float fromEdge = vertical ? EdgeMargin : EdgeMargin + width / 2f;
        float x = left ? fromEdge
            : right ? screenWidth - fromEdge
            : vertical ? EdgeMargin : screenWidth / 2f;
        return new JudgmentBarFrame(x, screenHeight / 2f, width, height, vertical, vertical && right);
    }

    /// <summary>기준선에서 한쪽 끝까지의 길이.</summary>
    public float HalfLength => (Vertical ? Height : Width) / 2f;

    public Box Whole => new(CenterX - Width / 2f, CenterY - Height / 2f, Width, Height);

    /// <summary>막대를 가로지르는 선. <paramref name="overhang"/>만큼 막대 밖으로 나오고, 음수면 그만큼 안쪽에서 끝난다.</summary>
    public Box Line(float offset, float thickness, float overhang) => Vertical
        ? new Box(CenterX - Width / 2f - overhang, CenterY - offset - thickness / 2f, Width + overhang * 2f, thickness)
        : new Box(CenterX + offset - thickness / 2f, CenterY - Height / 2f - overhang, thickness, Height + overhang * 2f);

    /// <summary>라벨 반대쪽 가장자리에 붙는 표시.</summary>
    public Box EdgeMark(float offset, float thickness, float length, float gap)
    {
        if (!Vertical) return new Box(CenterX + offset - thickness / 2f, CenterY + Height / 2f + gap, thickness, length);
        float x = LabelOnLeft ? CenterX + Width / 2f + gap : CenterX - Width / 2f - gap - length;
        return new Box(x, CenterY - offset - thickness / 2f, length, thickness);
    }

    public Box LabelBox => !Vertical ? new Box(CenterX - 90f, CenterY - Height / 2f - 28f, LabelWidth, LabelHeight)
        : LabelOnLeft ? new Box(CenterX - Width / 2f - LabelWidth - 10f, CenterY - LabelHeight / 2f, LabelWidth, LabelHeight)
        : new Box(CenterX + Width / 2f + 10f, CenterY - LabelHeight / 2f, LabelWidth, LabelHeight);
}
