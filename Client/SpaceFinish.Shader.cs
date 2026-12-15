internal static partial class SpaceFinish
{
    // Derivatives control both texture filtering and the handoff from a packed
    // contact chart to the vertex bake. Projections stay in rigid part space.
    internal const string Surface = """

        uniform bool plain_reference = false;
        uniform sampler2D contact_map : filter_linear, repeat_disable;
        uniform sampler2D panel_map : filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D alloy_map : filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D cell_map : filter_linear_mipmap_anisotropic, repeat_enable;
        varying vec3 coat_point;
        varying vec3 coat_axis;

        vec4 layer_at(vec2 p, bool alloy, bool cells) {
            if(cells) return texture(cell_map,p);
            if(alloy) return texture(alloy_map,p);
            return texture(panel_map,p*.5);
        }
        void coat(vec2 chart, vec2 baked, float kind, mat3 to_view,
                  inout vec3 paint, inout vec3 facing_normal, inout float rough) {
            if (plain_reference || baked.y==0.0 || kind<.30) return;
            bool cells = baked.x>1.5;
            bool wing = baked.x>3.5;
            float occ = baked.x-(wing?4.:(cells?2.:0.));
            if(baked.y>0.) {
                if(chart.x>0.) {
                    float texels = length(fwidth(chart))*4096.;
                    float resolved = 1.-smoothstep(1.,4.,texels);
                    occ = mix(occ,texture(contact_map,chart).r,resolved);
                }
                bool metal=kind>.6 && kind<.90;
                vec3 loc = coat_point*baked.y;
                // Two columns by four half-cells per physical collector tile.
                if(wing) loc.xy=vec2(abs(coat_point.x)-.55,coat_point.y)*(.5/vec2(.193,.171));
                float fine = 1.-smoothstep(.012,.065,length(fwidth(loc)));
                if((kind>.60 || cells) && fine>0.) {
                    vec3 w = pow(abs(coat_axis),vec3(10.));
                    w /= max(dot(w,vec3(1.)),.0001);
                    vec4 dx=layer_at(loc.zy,metal,cells);
                    vec4 dy=layer_at(loc.xz,metal,cells);
                    vec4 dz=layer_at(loc.xy,metal,cells);
                    vec4 pattern = dx*w.x+dy*w.y+dz*w.z;
                    vec2 mid=vec2(128./255.);
                    vec2 nx=(dx.rg-mid)*w.x,ny=(dy.rg-mid)*w.y,nz=(dz.rg-mid)*w.z;
                    vec3 slope=vec3(ny.x+nz.x,nx.y+nz.y,nx.x+ny.y);
                    vec3 slope_view=to_view*slope;
                    slope_view-=facing_normal*dot(facing_normal,slope_view);
                    facing_normal=normalize(facing_normal+slope_view*fine*(cells?1.05:1.92));
                    rough=clamp(rough+fine*((pattern.a-mid.x)*.55-(metal?.047:.024)),.12,.85);
                    paint*=mix(1.,pattern.b*(255./224.),fine);
                    if(cells)paint+=vec3(.035,.118,.16)*fine*max(0.,pattern.b-.84)*4.;
                }
            }
            float density=baked.y< -1.5?.36:(baked.y<0.?.63:.89);
            float cavity=clamp(occ*density,0.,1.);
            paint*=exp2(-vec3(1.48,1.36,1.19)*cavity);
            rough=mix(rough,.83,cavity*.42);
        }

        """;
}
