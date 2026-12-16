const OWNER='anhnv028cdt516';
const REPO='kthc-update';
const API=`https://api.github.com/repos/${OWNER}/${REPO}/releases`;
const $=id=>document.getElementById(id);
function esc(s=''){return String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));}
async function load(){try{const r=await fetch(API,{headers:{Accept:'application/vnd.github+json'}});if(!r.ok)throw Error(`GitHub trả về HTTP ${r.status}`);const data=await r.json();if(!data.length)throw Error('Chưa có bản phát hành nào.');const latest=data[0];$('state').textContent='Đã kết nối';$('version').textContent=latest.tag_name||latest.name||'Chưa đặt phiên bản';$('notes').textContent=(latest.body||'Chưa có ghi chú phát hành.').slice(0,1200);$('releaseLink').href=latest.html_url;$('download').href=latest.html_url;$('download').textContent='Tải bản phát hành';$('releases').innerHTML=data.slice(0,10).map(x=>`<p><b>${esc(x.tag_name||x.name)}</b> · ${new Date(x.published_at||x.created_at).toLocaleDateString('vi-VN')} · <a href="${esc(x.html_url)}" target="_blank" rel="noopener">Chi tiết / tải xuống</a></p>`).join('');}catch(e){$('state').textContent='Chưa có dữ liệu';$('version').textContent='Chưa phát hành';$('notes').textContent=e.message;$('releases').textContent='Sau khi tạo GitHub Release, phiên bản sẽ tự hiển thị tại đây.';$('download').style.display='none';}}
load();
