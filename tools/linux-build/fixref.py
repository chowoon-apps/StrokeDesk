# Replace the stub key token (only used by the UIAutomation stub references) with Microsoft's token.
import sys
path=sys.argv[1]; d=open(path,'rb').read()
stub=b'\x08'+bytes.fromhex('fb62f19fc3d65153'); real=b'\x08'+bytes.fromhex('31bf3856ad364e35')
n=d.count(stub); assert n>=1, 'stub token not found'
open(path,'wb').write(d.replace(stub,real)); print('patched',n)
