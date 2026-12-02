#include "ShaderApiReflectionSupport.hlsl"

/// <funchints>
///     <sg:ProviderKey>IMPRadialDissolveMask</sg:ProviderKey>
///     <sg:DisplayName>IMP Radial Dissolve Mask</sg:DisplayName>
///     <sg:ReturnDisplayName>Alpha Mask</sg:ReturnDisplayName>
///     <sg:SearchCategory>Injection Mold Protocol/2D VFX</sg:SearchCategory>
///     <sg:SearchTerms>IMP, Radial, Dissolve, Wipe, GroundZone</sg:SearchTerms>
/// </funchints>
/// <paramhints name="uv">
///     <sg:DisplayName>UV</sg:DisplayName>
///     <UV/>
///     <Default>UV0</Default>
/// </paramhints>
/// <paramhints name="maskFadeAngle">
///     <sg:DisplayName>Fade Angle (Deg)</sg:DisplayName>
///     <sg:Range>0, 360</sg:Range>
///     <sg:Default>360</sg:Default>
/// </paramhints>
/// <paramhints name="edgeSoftness">
///     <sg:DisplayName>Edge Softness</sg:DisplayName>
///     <sg:Range>0.01, 0.5</sg:Range>
///     <sg:Default>0.08</sg:Default>
/// </paramhints>
/// <paramhints name="alpha">
///     <sg:DisplayName>Alpha</sg:DisplayName>
///     <sg:Range>0, 1</sg:Range>
///     <sg:Default>1</sg:Default>
/// </paramhints>
UNITY_EXPORT_REFLECTION float IMP_RadialDissolveMask(
    float2 uv,
    float maskFadeAngle,
    float edgeSoftness,
    float alpha
)
{
    float2 centered = uv - float2(0.5, 0.5);
    float rad = atan2(centered.y, centered.x);
    float deg = degrees(rad < 0.0 ? rad + 6.2831853 : rad);
    float normAngle = saturate(maskFadeAngle / 360.0);
    float angleDiff = normAngle - (deg / 360.0);
    float mask = smoothstep(-edgeSoftness, edgeSoftness, angleDiff);
    float distFade = 1.0 - smoothstep(0.42, 0.5, length(centered));
    return saturate(mask * distFade * alpha);
}

/// <funchints>
///     <sg:ProviderKey>IMPChargeUpGlow</sg:ProviderKey>
///     <sg:DisplayName>IMP Charge Up Glow</sg:DisplayName>
///     <sg:ReturnDisplayName>HDR Color</sg:ReturnDisplayName>
///     <sg:SearchCategory>Injection Mold Protocol/2D VFX</sg:SearchCategory>
///     <sg:SearchTerms>IMP, Charge, Glow, DropStrike, Beam</sg:SearchTerms>
/// </funchints>
/// <paramhints name="uv">
///     <sg:DisplayName>UV</sg:DisplayName>
///     <UV/>
///     <Default>UV0</Default>
/// </paramhints>
/// <paramhints name="baseColor">
///     <sg:DisplayName>Glow Color</sg:DisplayName>
///     <sg:Color/>
///     <sg:Default>1, 0.72, 0.25, 1</sg:Default>
/// </paramhints>
/// <paramhints name="chargeUp">
///     <sg:DisplayName>Charge Up</sg:DisplayName>
///     <sg:Range>0, 1</sg:Range>
///     <sg:Default>0.5</sg:Default>
/// </paramhints>
UNITY_EXPORT_REFLECTION float4 IMP_ChargeUpGlow(
    float2 uv,
    float4 baseColor,
    float chargeUp
)
{
    float2 p = (uv - float2(0.5, 0.5)) * 2.0;
    float r = length(p);
    float core = pow(saturate(1.0 - r), lerp(2.6, 1.1, saturate(chargeUp)));
    float intensity = core * (0.4 + 1.8 * saturate(chargeUp));
    return float4(baseColor.rgb * intensity, saturate(baseColor.a * core));
}

/// <funchints>
///     <sg:ProviderKey>IMPStatusEffectOverlay</sg:ProviderKey>
///     <sg:DisplayName>IMP Status Effect Overlay</sg:DisplayName>
///     <sg:ReturnDisplayName>Overlay RGBA</sg:ReturnDisplayName>
///     <sg:SearchCategory>Injection Mold Protocol/2D VFX</sg:SearchCategory>
///     <sg:SearchTerms>IMP, Status, Burning, Poison, Stasis, Blessed, Overlay</sg:SearchTerms>
/// </funchints>
/// <paramhints name="uv">
///     <sg:DisplayName>UV</sg:DisplayName>
///     <UV/>
///     <Default>UV0</Default>
/// </paramhints>
/// <paramhints name="statusColor">
///     <sg:DisplayName>Status Color</sg:DisplayName>
///     <sg:Color/>
///     <Default>1, 0.5, 0.15, 1</Default>
/// </paramhints>
/// <paramhints name="pulsePhase">
///     <sg:DisplayName>Pulse Phase</sg:DisplayName>
///     <sg:Range>0, 6.283185</sg:Range>
///     <sg:Default>0</sg:Default>
/// </paramhints>
/// <paramhints name="intensity">
///     <sg:DisplayName>Intensity</sg:DisplayName>
///     <sg:Range>0, 2</sg:Range>
///     <sg:Default>1</sg:Default>
/// </paramhints>
UNITY_EXPORT_REFLECTION float4 IMP_StatusEffectOverlay(
    float2 uv,
    float4 statusColor,
    float pulsePhase,
    float intensity
)
{
    float2 centered = (uv - float2(0.5, 0.5)) * 2.0;
    float dist = length(centered);
    float pulse = 0.65 + 0.35 * sin(pulsePhase);
    float rim = smoothstep(0.35, 0.95, dist) * (1.0 - smoothstep(0.92, 1.0, dist));
    float body = saturate(1.0 - dist) * 0.45;
    float alpha = saturate((rim + body) * pulse * statusColor.a);
    return float4(statusColor.rgb * intensity * (0.85 + 0.3 * pulse), alpha);
}
