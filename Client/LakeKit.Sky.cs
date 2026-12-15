internal sealed partial class LakeKit
{
    private const string Sky="""
        shader_type spatial;
        render_mode unshaded,cull_front,depth_draw_never;
        uniform vec3 sun;
        uniform float phase;
        uniform float density;
        uniform bool aurora;
        varying vec3 point;
        void vertex(){point=VERTEX;}
        """+Noise+"""
        void fragment(){
            vec3 dir=normalize(point);
            float dust=lnoise(dir*6.1)+.48*lnoise(dir*17.3);
            float height=abs(dot(dir,normalize(vec3(.37,.66,.61)))+.28*(dust-.67));
            float band=exp(-height*6.41);
            vec3 tone=vec3(.007,.016,.041)+vec3(.068,.09,.145)*band*dust;
            for(int i=0;i<3;i++){
                vec3 cell=dir*(i==0?136.:(i==1?253.:495.));
                float seed=lseed(floor(cell));
                float star=smoothstep(.966-band*.11,.999,seed)*(1.-smoothstep(.019,.175,length(fract(cell)-.5)));
                tone+=star*mix(vec3(.49,.63,1.),vec3(1.,.82,.58),fract(seed*98.91));
            }
            float cosine=clamp(dot(dir,sun),0.,1.);
            float twilight=smoothstep(-.19,.22,sun.y);
            float air=1.-smoothstep(181.,218.,length(CAMERA_POSITION_WORLD));
            float nearplane=exp(-max(0.,dir.y)*9.7);
            float glow=pow(cosine,18.);
            vec3 zenith=mix(vec3(.014,.055,.127),vec3(.125,.363,.623),twilight);
            vec3 dawn=mix(vec3(.044,.119,.223),vec3(.582,.743,.887),twilight);
            dawn+=vec3(.46,.247,.093)*(1.-smoothstep(.024,.74,abs(sun.y)))*twilight;
            vec3 local=mix(zenith,dawn,nearplane);
            local+=vec3(.56,.32,.17)*glow;
            tone=mix(tone,local,air*(.53+.36*twilight+.09*density));
            if(aurora){
                float w=lfbm(dir*vec3(5.,2.,4.)+vec3(sin(phase),0.,cos(phase)));
                float pole=exp(-abs(dir.y-.36-.31*(w-.5))*16.);
                float stripe=lnoise(dir*vec3(88.,4.,32.));
                tone+=mix(vec3(.13,.84,.65),vec3(.47,.27,.91),w)*pole*(.27+.73*stripe)*air;
            }
            tone+=vec3(1.,.8,.53)*(.063*glow+.53*pow(cosine,531.)+step(.99984,cosine));
            ALBEDO=tone;
        }
        """;
    private const string Clouds="""
        shader_type spatial;
        render_mode unshaded,cull_disabled,depth_draw_never;
        uniform vec3 sun;
        uniform float humidity;
        uniform float front;
        varying vec3 point;
        void vertex(){point=VERTEX;}
        """+Noise+"""
        void fragment(){
            vec3 n=normalize(point);
            vec3 axis=vec3(cos(front),0.,sin(front));
            float local=1.-smoothstep(.22,.62,length(n-vec3(0.,1.,0.)));
            float blend=lfbm(n*vec3(5.,17.,8.)+axis*.32);
            float swirl=lfbm(n*vec3(14.,36.,24.)+axis*.37+blend*3.81);
            float mist=lnoise(n*vec3(89.,116.,98.)+swirl*5.17);
            float field=swirl*.63+mist*.19+blend*.18;
            float amount=smoothstep(.49+.12*local-.143*humidity*local,.746,field);
            float core=1.-smoothstep(.11,.24,length(n-vec3(0.,1.,0.)));
            float lit=smoothstep(-.19,.48,dot(n,sun));
            vec3 shade=mix(vec3(.073,.14,.208),vec3(.951,.954,.961),lit);
            shade*=.72+.27*mist+.16*amount;
            float opacity=mix(.79,.39+.22*humidity,local);
            ALBEDO=shade;
            ALPHA=amount*opacity*(1.-.71*core);
        }
        """;
    private const string Limb="""
        shader_type spatial;
        render_mode unshaded,cull_front,depth_draw_never,blend_add;
        uniform vec3 sun;
        varying vec3 point;
        void vertex(){point=VERTEX;}
        void fragment(){
            vec3 n=normalize(point);
            float side=clamp(abs(dot(NORMAL,VIEW)),0.,1.);
            float daylight=smoothstep(-.38,.39,dot(n,sun));
            float rim=smoothstep(.026,.309,side);
            ALBEDO=mix(vec3(.06,.193,.43),vec3(.269,.62,1.),daylight);
            ALPHA=rim*(.16+.27*daylight);
        }
        """;
}
