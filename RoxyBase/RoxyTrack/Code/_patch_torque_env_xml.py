p='torque_env.py'; s=open(p,encoding='utf-8').read()
s=s.replace('''    def __init__(self):
        super().__init__()
        # перегрузить модель на torque-вариант
        from roxy_model import Roxy
        self.r = Roxy(xml=TORQUE_XML)''','''    def __init__(self, torque_xml=None, gains_xml=None):
        super().__init__()
        # перегрузить модель на torque-вариант
        from roxy_model import Roxy
        self.torque_xml = torque_xml or TORQUE_XML
        self.gains_xml = gains_xml or os.path.join(HERE, 'roxy_track_v3_pos.xml')
        self.r = Roxy(xml=self.torque_xml)''')
s=s.replace("        self._load_pos_gains()\n\n    def _load_pos_gains(self):\n        import re\n        s = open(os.path.join(HERE, 'roxy_track_v3_pos.xml'), encoding='utf-8').read()","        self._load_pos_gains(self.gains_xml)\n\n    def _load_pos_gains(self, xml_path=None):\n        import re\n        s = open(xml_path or self.gains_xml, encoding='utf-8').read()")
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('TorqueEnv patched')
