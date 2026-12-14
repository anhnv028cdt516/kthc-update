const REPO='anhnv028cdt516/kthc-update';const API='https://api.github.com/repos/'+REPO+'/releases?per_page=30';
const $=id=>document.getElementById(id);const fmt=n=>{if(!Number.isFinite(n))return '';const u=['B','KB','MB','GB'];let i=0;while(n>=1024&&i<u.length-1){n/=1024;i++}return n.toFixed(i?1:0)+' '+u[i]};
const INSTALLER_TAGS=['installer-v24.2','installer-v24.1'];
function escapeHtml(s){return String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]))}
function renderInstaller(releases){
 const wrap=$('installerAssets');
 const versions=INSTALLER_TAGS.map(tag=>releases.find(r=>r.tag_name===tag&&!r.draft&&!r.prerelease)).filter(Boolean);
 if(!versions.length){$('installerVersion').textContent='Chưa có bộ cài';$('installerNotes').textContent='Hiện chưa tìm thấy Release bộ cài trên GitHub.';wrap.innerHTML='<p>Vui lòng mở <a href="https://github.com/'+REPO+'/releases" target="_blank" rel="noopener">GitHub Releases</a> để xem các phiên bản đã phát hành.</p>';return}
 $('installerVersion').textContent='Chọn phiên bản cần tải';
 $('installerNotes').textContent='Nhấn Tải để tải trực tiếp bộ cài từ GitHub. Không cần kiểm tra SHA-256 tại màn hình này.';
 wrap.innerHTML=versions.map(r=>{
   const a=r.assets.find(x=>/\.exe$/i.test(x.name));
   if(!a)return '';
   return '<div class="asset"><div><strong>Phần mềm KTHC phiên bản '+escapeHtml(r.tag_name.replace('installer-v',''))+'</strong><small>'+fmt(a.size)+' · '+a.download_count+' lượt tải</small></div><a class="btn primary" href="'+a.browser_download_url+'" rel="noopener">Tải bộ cài</a></div>';
 }).join('');
 $('installerReleaseLink').href='https://github.com/'+REPO+'/releases';
}
function renderUpdates(releases){const rels=releases.filter(r=>!r.draft&&!r.prerelease&&!r.tag_name.startsWith('installer-'));const r=rels[0];if(!r){$('state').textContent='Chưa có Release cập nhật';return}$('version').textContent=r.name||r.tag_name;$('releaseLink').href=r.html_url;$('notes').textContent=r.body||'Không có ghi chú phát hành.';const a=r.assets.find(x=>x.name==='PhanMemKTHC_24.2.zip')||r.assets[0];if(a){$('download').href=a.browser_download_url;$('download').textContent='Tải '+a.name}else{$('download').style.display='none'}$('releases').innerHTML=rels.map(x=>'<p><a href="'+x.html_url+'" target="_blank" rel="noopener">'+escapeHtml(x.name||x.tag_name)+'</a> · '+new Date(x.published_at).toLocaleDateString('vi-VN')+'</p>').join('')}
(async()=>{try{const response=await fetch(API,{headers:{Accept:'application/vnd.github+json'}});if(!response.ok)throw new Error('GitHub API '+response.status);const releases=await response.json();$('state').textContent='Đã kết nối GitHub';renderInstaller(releases);renderUpdates(releases)}catch(e){$('state').textContent='Không kết nối được GitHub';$('installerAssets').textContent='Không tải được danh sách bộ cài. Vui lòng mở GitHub Releases trực tiếp.';$('installerNotes').textContent=e.message;$('releases').textContent='Không tải được danh sách phiên bản.'}})();