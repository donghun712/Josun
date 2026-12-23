// Replace indigo cloth and crimson sleeves while preserving skin, leather and metal.
float3 UnitUniform(float3 c, float role)
{
    if (role < .5) return c;
    float cloth = smoothstep(.025,.105,c.b-max(c.r,c.g));
    float sleeve = smoothstep(.07,.24,c.r-max(c.g,c.b)) * (1-smoothstep(.19,.37,c.g));
    float3 fabric = role < 1.5 ? float3(.65,.84,1.03) : role < 2.5 ? float3(.34,.98,.78) : float3(1.13,.78,.38);
    float3 trim = role < 1.5 ? float3(.44,.60,.77) : role < 2.5 ? float3(.73,.56,.31) : float3(.58,.39,.29);
    return lerp(lerp(c, c.b*fabric,cloth), c.r*trim,sleeve);
}
