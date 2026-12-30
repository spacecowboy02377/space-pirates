"""Compile the actual orbital and mapped Lit passes using Windows D3DCompiler, not Unity."""
import os
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'Tools/Rendering'))


@unittest.skipUnless(os.name == 'nt', 'Windows D3DCompiler required')
class ShaderTests(unittest.TestCase):
    def test_hdrp_vertex_and_pixel_shaders(self):
        import check_shaders as shaders
        source = shaders.HAZE.read_text(encoding='utf-8-sig')
        compiled = shaders.compile_haze(source)
        self.assertEqual(set(compiled), {'vert', 'frag'})
        for bytecode in compiled.values():
            self.assertEqual(bytecode[:4], b'DXBC')

    def test_unknown_transform_is_rejected(self):
        import check_shaders as shaders
        source = shaders.HAZE.read_text(encoding='utf-8-sig')
        with self.assertRaisesRegex(ValueError, 'MissingTransform'):
            shaders.compile_haze(source.replace('TransformObjectToWorld(', 'MissingTransform('))

    def test_unknown_lit_keyword_is_rejected(self):
        import check_shaders as shaders
        with self.assertRaisesRegex(ValueError, '_NOT_A_LIT_FEATURE'):
            shaders.compile_lit('GBuffer', '_NOT_A_LIT_FEATURE')

    def test_deferred_clouds_need_equal_depth(self):
        import check_shaders as shaders
        # In non-debug HDRP the GBuffer pass trusts the alpha-tested depth prepass.
        for name, clips in [('DepthOnly', True), ('MotionVectors', True), ('GBuffer', False)]:
            with self.subTest(name=name):
                pixel = shaders.compile_lit(name, '_ALPHATEST_ON')['Frag']
                self.assertEqual('discard_' in shaders.disassemble(pixel), clips)

    def test_hdri_uses_exposure_for_the_view_not_the_probe(self):
        import check_shaders as shaders
        for name in ('FragBaking', 'FragRender'):
            with self.subTest(name=name):
                listing = shaders.disassemble(shaders.compile_sky(name)[name])
                self.assertRegex(listing, r'_Cubemap\s+texture\s+float4\s+cube')
                self.assertEqual('_ExposureTexture' in listing, name == 'FragRender')

    def test_earth_binds_night_alongside_mapped_rock(self):
        import check_shaders as shaders
        code = shaders.compile_lit('GBuffer', '_EMISSIVE_COLOR_MAP')['Frag']
        listing = shaders.disassemble(code)
        for name in ('_BaseColorMap', '_NormalMap', '_MaskMap', '_EmissiveColorMap'):
            self.assertRegex(listing, rf'{name}\s+texture\s+float4\s+2d')

    def test_glass_writes_motion_target(self):
        import check_shaders as shaders
        base = '_SURFACE_TYPE_TRANSPARENT _ENABLE_FOG_ON_TRANSPARENT'
        for writes in (False, True):
            flags = base + (' _TRANSPARENT_WRITES_MOTION_VEC' if writes else '')
            listing = shaders.disassemble(shaders.compile_lit('Forward', flags)['Frag'])
            self.assertEqual(listing.count('SV_Target'), 2 if writes else 1)


if __name__ == '__main__':
    unittest.main()
