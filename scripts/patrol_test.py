"""The round tells only what is new, remembers the rest and does not trust the model blindly. Without a network."""
import json, pathlib, sys, tempfile, unittest
from unittest import mock

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import patrol
from patrol import STATUS

FAMILY = [{'name': 'Мак', 'repo': 'some/poppy', 'task': 7}, {'name': 'Лён', 'repo': 'some/flax'}]


def seen(broken=None, found=None, **more):
    return {'commit': 'abc', 'states': {name: 'нет' for name in broken or {}}, 'broken': broken or {}, 'excused': {}, 'strange': [], 'read': None if found is None else {'commit': 'abc', 'marks': {}, 'found': found}} | more


def one(rule, where='a.cs:1', verdict='broken', why='Так нельзя'): return {'rule': rule, 'verdict': verdict, 'where': where, 'why': why}


@mock.patch.object(patrol, 'FAMILY', FAMILY)
class Patrol(unittest.TestCase):
    def test_ticket_is_only_about_what_no_open_ticket_tells(self):
        now = {'some/poppy': seen({'net-told': 'нет: a.cs:1'}, [one('idle-cpu'), one('calm-still', 'b.cs:3')], states={'net-told': 'нет', 'look-names': 'посмотреть', 'tray-open': 'да'}), 'some/flax': seen()}
        count, body = patrol.ticket(now, set())
        self.assertEqual(count, 4)
        for key in ('net-told no', 'idle-cpu no', 'calm-still no', 'look-names ask'): self.assertIn(f'<!-- item some/poppy {key} -->', body)
        self.assertNotIn('Лён', body)
        known = {key for _, _, key in patrol.LINE.findall(body)}
        moved = now | {'some/poppy': now['some/poppy'] | {'broken': {'net-told': 'нет: a.cs:9'}}}
        self.assertEqual(patrol.ticket(moved, known), (0, ''))

    def test_ticket_is_ticked_by_what_is_seen(self):
        now = {'some/poppy': seen({'net-told': 'нет', 'tray-open': 'нет'}), 'some/flax': seen({'net-told': 'нет'})}
        body = patrol.ticket(now, set())[1].replace('net-told`: нет <', 'net-told`: нет → some/poppy#9 <', 1).replace('[ ]', '[x]', 1)
        after = patrol.ticked(body, {'some/poppy': seen({'net-told': 'нет'}), 'some/flax': {'failed': 'нет сети'}})
        self.assertEqual([box for box, *_ in patrol.LINE.findall(after)], [' ', 'x', ' '])  # Ticked by hand, but broken; mended; not looked at.
        self.assertIn('→ some/poppy#9', after)

    def test_check_goes_before_the_answer(self):
        got = seen({'net-told': 'нет'}, [one('idle-cpu')], states={'net-told': 'нет', 'idle-cpu': 'ответ', 'tray-open': 'ответ', 'look-names': 'посмотреть'})
        self.assertEqual([patrol.standing(got, name) for name in ('net-told', 'idle-cpu', 'tray-open', 'look-names', 'no-such')], ['**нет**', '**нет**', 'да', 'нет ответа', 'не проверено'])

    def test_reply_is_a_claim_and_the_check_decides(self):
        rows = [('feedback-crash', patrol.conform.NO, 'нет Crash.Watch', 'Надо'), ('journal-run', patrol.conform.LOOK, 'код', 'Надо'), ('calm-memory', patrol.conform.LOOK, 'замер', 'Надо')]
        def after(word, reader=None, old=None, state=lambda _: True):
            said = {name: {'word': word, 'main': 'some/poppy#9', 'why': 'a.cs:1'} for name, *_ in rows}
            with mock.patch.object(patrol.conform, 'report', return_value=(rows, [])), mock.patch.object(patrol.conform, 'Program'), mock.patch.object(patrol.conform, 'git', return_value='abc'):
                return patrol.look('.', old or {}, reader, said=said, state_of=state)
        report = patrol.ticket({'some/poppy': seen({'feedback-crash': 'нет', 'journal-run': 'нет', 'calm-memory': 'нет'}), 'some/flax': seen()}, set())[1]
        def lines(got): return patrol.LINE.findall(patrol.ticked(report, {'some/poppy': got}))
        got = after('в работе', None, {'read': {'commit': 'abc', 'marks': {}, 'found': [one('journal-run')]}})
        self.assertEqual(patrol.open_items('some/poppy', got), {})
        self.assertEqual([box for box, *_ in lines(got)], [' '] * 3)  # In work is not mended.
        self.assertTrue(all('в работе, some/poppy#9' in words for _, words, _ in lines(got)))
        closed = after('в работе', lambda *_, **__: [one('journal-run', verdict='fixed')], state=lambda _: False)  # Mended, and nobody has said so.
        self.assertEqual(patrol.standing(closed, 'journal-run'), 'да')
        self.assertIn('проверка не согласна', closed['status']['feedback-crash'])
        self.assertEqual(after('в работе', state=mock.Mock(side_effect=RuntimeError))['unknown'], ['some/poppy#9'])
        got = after('сделано', lambda *_, **__: [])  # Said nothing: not a «да», and asked again.
        self.assertIn('проверка не согласна', got['status']['feedback-crash'])
        self.assertIn('ждёт проверки', patrol.standing(got, 'journal-run'))
        self.assertIn('решает автор', patrol.standing(got, 'calm-memory'))
        author = patrol.followed([('calm-memory', patrol.conform.SAID, '76 МБ', 'Надо')], {'calm-memory': {'word': 'сделано', 'main': 'some/poppy#9', 'why': ''}}, None)
        self.assertEqual((author[0][0][1], author[1]), (patrol.conform.SAID, {}))
        reader = mock.Mock(return_value=[one('journal-run', verdict='fixed')])
        got = after('сделано', reader, got)
        self.assertEqual(patrol.standing(got, 'journal-run'), 'да')
        self.assertEqual({key.split()[1]: box for box, _, key in lines(got)}, {'feedback-crash': ' ', 'journal-run': 'x', 'calm-memory': ' '})
        self.assertEqual(patrol.standing(after('сделано', reader, got), 'journal-run'), 'да')
        got = after('сделано', lambda *_, **__: [one('journal-run')])
        self.assertEqual(patrol.standing(got, 'journal-run'), '**нет**')
        self.assertIn('проверка не согласна', got['status']['journal-run'])

    def test_part_of_an_exception_may_be_in_work(self):
        rows = [('look-window', patrol.conform.EXCUSED, 'Окно звонка (24.12.2026)', 'Надо')]
        said = {'look-window': {'word': 'в работе', 'main': 'some/poppy#9', 'why': ''}}
        after, status, *_ = patrol.followed(rows, said, lambda _: True)
        self.assertEqual((after[0][1], status), (patrol.conform.WORK, {'look-window': 'в работе, some/poppy#9'}))
        after, status, claimed, _ = patrol.followed(rows, said, lambda _: False)
        self.assertEqual((after, status, claimed), (rows, {}, []))  # Done: only the exception is left.

    def test_reply_is_read(self):
        text = '/ответ some/poppy net-told, idle-cpu: в работе some/poppy#9\nслова\n/ответ some/poppy tray-open: исключение 24.12.2026. Значка нет'
        text = text.replace('idle-cpu', 'net-only')
        said, unclear = patrol.understood(text)
        self.assertEqual((set(said), unclear), ({'some/poppy net-told', 'some/poppy net-only', 'some/poppy tray-open'}, 0))
        self.assertEqual(said['some/poppy tray-open'], {'word': 'исключение', 'why': 'Значка нет (24.12.2026)'})
        for bad in ('net-told: сделано', 'net-told: сделано other/repo#1', 'no-rule: сделано some/poppy#1', 'net-told: исключение Так', 'net-told: готово'):
            self.assertEqual(patrol.understood(f'/ответ some/poppy {bad}'), ({}, 1), bad)

    def test_only_the_owner_is_heard_and_the_last_word_counts(self):
        def comment(who, when, word): return {'authorAssociation': who, 'createdAt': when, 'body': f'/ответ some/poppy net-told: {word} some/poppy#9'}
        reports = [{'comments': [comment('OWNER', '2', 'сделано'), comment('NONE', '3', 'в работе')]}, {'comments': [comment('OWNER', '1', 'в работе')]}]
        with mock.patch.object(patrol, 'run', return_value=json.dumps(reports)): self.assertEqual(patrol.replies()['some/poppy net-told']['word'], 'сделано')

    def test_new_is_laid_out_by_works_and_only_as_tickets(self):
        now = {'some/poppy': seen({'net-told': 'нет', 'journal-run': 'нет', 'garden-version': 'нет', 'look-names': 'нет'}, [one('look-names', verdict='script-wrong')], states={'journal-work': 'посмотреть'}), 'some/flax': seen({'net-told': 'нет'}, [], unread='лимит')}
        report = patrol.ticket(now, set())[1]
        answered = patrol.ticked(report, {'some/poppy': now['some/poppy'] | {'work': ['garden-version'], 'status': {'garden-version': 'в работе, some/poppy#3'}}})
        did, there = [], [{'number': 4, 'title': patrol.WORKS[1][1], 'body': '', 'author': {'login': 'some'}, 'labels': []}]
        now['some/poppy']['covers'] = {}
        def run(*words, text=None):
            did.append((words, text))
            if words[2] == 'create': return 'https://github.com/some/poppy/issues/9\n'
            return json.dumps([{'number': 5, 'body': answered}] if '--label' in words else there)
        with mock.patch.object(patrol, 'run', run): self.assertEqual(patrol.lay(now), 'задачи: some/poppy#4, some/poppy#9')
        self.assertEqual({words[:2] for words, _ in did}, {('gh', 'issue')})
        self.assertLessEqual({words[2] for words, _ in did}, {'list', 'create', 'edit', 'comment'})
        said = [words[-1] for words, _ in did if words[2] == 'comment' and words[3] == '5']
        self.assertEqual(said, ['/ответ some/poppy journal-run, journal-work: в работе some/poppy#4\n/ответ some/poppy net-told: в работе some/poppy#9'])  # In one comment. Not the answered one, not a mistake of the script, not what was not read.
        self.assertEqual([patrol.understood(line)[1] for line in said], [0])
        text = next(text for words, text in did if words[2] == 'edit')
        self.assertIn('/ответ some/poppy net-told: сделано some/poppy#9', text)

    def test_ticket_that_is_already_there_is_taken(self):
        def one_ticket(number, title, body='', who='some'): return {'number': number, 'title': title, 'body': body, 'author': {'login': who}, 'labels': []}
        there = [one_ticket(2, 'Тише в фоне', '- [x] `net-told`\n- [ ] `idle-cpu`'), one_ticket(3, 'Рассказать про сеть'), one_ticket(8, 'net-told', who='stranger')]
        now = {'some/poppy': seen({'net-told': 'нет', 'idle-cpu': 'нет', 'look-names': 'нет'}, []), 'some/flax': seen()}
        report = patrol.ticket(now, set())[1]
        def after(covers):
            did = []
            def run(*words, text=None):
                did.append(words)
                return 'https://github.com/some/poppy/issues/9' if words[2] == 'create' else json.dumps([{'number': 5, 'body': report}] if '--label' in words else there)
            with mock.patch.object(patrol, 'run', run): told = patrol.lay({'some/poppy': now['some/poppy'] | {'covers': covers}})
            return told, sum(words[2] == 'create' for words in did), [words[-1] for words in did if words[2] == 'comment' and words[3] == '5']
        told, made, said = after({'net-told': 3, 'look-names': 77})  # 77 is closed or invented.
        self.assertEqual((made, said), (1, ['\n'.join(f'/ответ some/poppy {rule}: в работе some/poppy#{n}' for rule, n in (('idle-cpu', 2), ('net-told', 3), ('look-names', 9)))]))
        told, made, said = after(None)  # Nobody has compared: only what a ticket names.
        self.assertEqual((made, len(said), 'не сверено' in told), (0, 1, True))

    def test_key_may_only_write_tickets(self):
        def after(**codes):
            def run(words, input, **_):
                what = words[4].split('/')[-1]
                return mock.Mock(stderr=f'gh: No (HTTP {422 if what == "refs" and "sha" not in input else codes[what]})')  # As GitHub does.
            with mock.patch.object(patrol.subprocess, 'run', run): patrol.safe(['some/poppy'])
        after(issues=422, refs=403, pulls=403)
        for codes, words in ((dict(issues=403, refs=403, pulls=403), 'не может'), (dict(issues=422, refs=422, pulls=403), 'может больше'), (dict(issues=422, refs=403, pulls=422), 'может больше'), (dict(issues=401, refs=401, pulls=401), 'не проверить')):
            with self.assertRaisesRegex(RuntimeError, words): after(**codes)

    def test_tickets_are_compared_by_meaning(self):
        there, asked = [{'number': 2, 'title': 'Тише', 'body': '`idle-cpu`'}, {'number': 3, 'title': 'Сеть', 'body': ''}], []
        def after(answer, items=('idle-cpu', 'net-told', 'look-names')):
            with tempfile.TemporaryDirectory() as folder:
                def asker(_, words):
                    asked.append((words, pathlib.Path(folder, patrol.TICKETS).read_text('utf-8')))
                    return '```json\n' + json.dumps(answer) + '\n```'
                return patrol.covered(folder, 'some/poppy', dict.fromkeys(items, 'нет'), there, asker)
        self.assertEqual(after([{'rule': 'net-told', 'ticket': 3}, {'rule': 'look-names', 'ticket': 55}]), {'net-told': 3})
        self.assertNotIn('- idle-cpu', asked[0][0])  # A ticket names it: nothing to ask.
        self.assertIn('Задача 3: Сеть', asked[0][1])
        with self.assertRaises(ValueError): after([{'rule': 'net-told', 'ticket': 3}])  # Silence is not «there is none».
        asked.clear()
        self.assertEqual((after([], ['idle-cpu']), asked), ({}, []))

    def test_reply_is_shown_at_once(self):
        report, did = patrol.ticket({'some/poppy': seen({'net-told': 'нет', 'tray-open': 'нет'}), 'some/flax': seen()}, set())[1], []
        def run(*words, text=None):
            did.append((words[2], text))
            return json.dumps([{'number': 5, 'body': report}])
        with mock.patch.object(patrol, 'run', run):
            self.assertFalse(patrol.note('5', '/ответ some/poppy net-told: в работе some/poppy#9'))
            self.assertEqual([STATUS in words for _, words, _ in patrol.LINE.findall(did[-1][1])], [True, False])
            self.assertTrue(patrol.note('5', '/ответ some/poppy net-told: сделано some/poppy#9. a.cs:1'))
            patrol.note('5', '/ответ чепуха')
        self.assertEqual(did[-1][0], 'comment')

    def test_claim_without_an_answer_is_asked_about_again(self):
        rows, asked = [('journal-run', patrol.conform.LOOK, 'код', 'Надо')], []
        before = {'read': {'commit': 'old', 'marks': {'journal-run': 'other'}, 'found': [one('journal-run')]}}
        def after(*answers):
            asked.clear()
            def reader(*_, only=None, **__):
                asked.append(only)
                if isinstance(got := answers[len(asked) - 1], Exception): raise got
                return got
            with tempfile.TemporaryDirectory() as folder, mock.patch.object(patrol.conform, 'report', return_value=(rows, [])), mock.patch.object(patrol.conform, 'Program'), mock.patch.object(patrol.conform, 'git', return_value='abc'):
                return patrol.look(folder, before, reader, said={'journal-run': {'word': 'сделано', 'main': 'some/poppy#9', 'why': 'a.cs:1'}})
        self.assertEqual(patrol.standing(after([], [one('journal-run', verdict='fixed')]), 'journal-run'), 'да')
        self.assertEqual(asked, [None, ['journal-run']])
        self.assertIn('не согласна', after([one('journal-run')])['status']['journal-run'])
        self.assertEqual(asked, [None])  # A plain answer is enough.
        for again in ([], RuntimeError('no allowance')):  # Not mended, but not refused either.
            got = after([], again)
            self.assertIn('ждёт проверки', got['status']['journal-run'])
            self.assertEqual(patrol.standing(got, 'journal-run'), '**нет**')
            self.assertNotIn('journal-run', got['read']['marks'])

    def test_silence_of_the_model_mends_nothing(self):
        old = [one('look-window'), one('icons-common'), one('net-told'), one('idle-cpu', verdict='unsure')]
        now = patrol.merged(old, [one('icons-common', verdict='fixed'), one('net-told', 'b.cs:2'), one('journal-run')])
        self.assertEqual([(f['rule'], f['where']) for f in now], [('look-window', 'a.cs:1'), ('net-told', 'b.cs:2'), ('journal-run', 'a.cs:1')])

    def test_unsure_is_only_on_the_page(self):
        got = seen({}, [one('idle-cpu', verdict='unsure')])
        self.assertEqual(patrol.open_items('some/poppy', got), {})
        self.assertIn('Не уверен', patrol.page({'some/poppy': got, 'some/flax': seen()}, '', ''))

    def test_model_knows_what_is_expected_and_what_is_in_work(self):
        said = patrol.task('.', [('journal-run', patrol.conform.WORK, 'код', 'Надо')], [])
        self.assertIn('Улучшений не придумывать', said)
        self.assertIn('- journal-run: код', said)

    def test_round_writes_tickets_and_the_page(self):
        now = {'some/poppy': seen({'net-told': 'нет'}), 'some/flax': seen()}
        old = patrol.ticket({'some/poppy': seen({'tray-open': 'нет'}), 'some/flax': seen()}, set())[1]
        said = []
        def run(*words, text=None):
            said.append((words, text))
            if words[:3] == ('gh', 'issue', 'list'): return json.dumps([{'number': 5, 'body': old}] if patrol.ROUND in words else [{'number': 1, 'body': '', 'state': 'CLOSED'}])
            return 'https://example.com/6'
        with mock.patch.object(patrol, 'run', run): self.assertEqual(patrol.tell(now), 'новое: https://example.com/6; закрыто: 5')
        did = [(words[2], words[3]) for words, _ in said if words[1] == 'issue' and words[2] != 'list']
        self.assertEqual(did, [('edit', '5'), ('close', '5'), ('create', '--title'), ('reopen', '1'), ('edit', '1')])

    def test_page_remembers_its_state(self):
        body = patrol.page({'some/poppy': seen({'look-names': 'a -- b --> c'}, [one('net-told', why='@all | <b>')], unread='нет лимита'), 'some/flax': {'failed': 'нет сети'}}, '24.12.2026', 'v1')
        self.assertEqual(list(patrol.remembered(body)), ['some/poppy'])
        self.assertEqual(patrol.remembered(body)['some/poppy']['read']['commit'], 'abc')
        for words in ('some/poppy#7', 'Не удалось проверить', 'нет лимита'): self.assertIn(words, body)
        self.assertNotIn('@all', body.split('<!-- state')[0])
        self.assertEqual(patrol.remembered('чужой текст'), {})

    def test_page_counts_what_the_month_has_cost(self):
        month = patrol.when_month()
        def look(place, old, reader, *_):
            patrol.SPENT.all.append(3.5)
            return seen()
        old = {one['repo']: seen(spent=was) for one, was in zip(FAMILY, ([month, 37], ['2000-01', 99]))}
        with mock.patch.object(patrol, 'look', look), mock.patch.object(patrol, 'run'), mock.patch.object(patrol, 'replies', return_value={}): got = patrol.around(old, 'reader')
        self.assertEqual([got[one['repo']]['spent'] for one in FAMILY], [[month, 40.5], [month, 3.5]])  # Another month starts from nothing.
        self.assertEqual(patrol.spent(patrol.remembered(patrol.page(got, '26.12.2026', 'v1')), month), 44)

    def test_invented_places_and_rules_are_dropped(self):
        with tempfile.TemporaryDirectory() as folder:
            pathlib.Path(folder, 'a.cs').write_text('1\n2\n', 'utf-8')
            said = [one('net-told', 'a.cs:2'), one('net-told', 'a.cs:3'), one('net-told', 'no.cs:1'), one('no-rule'), one('net-told', '../x'), one('net-told', verdict='fine')]
            self.assertEqual(patrol.judged('Вот.\n```json\n' + json.dumps(said) + '\n```', folder), said[:1])
            many = [one('net-told', 'no.cs:1, `a.cs:1-2`; b.cs', 'fixed')]  # What is mended is often seen in several files.
            self.assertEqual([got['where'] for got in patrol.judged('```json\n' + json.dumps(many) + '\n```', folder)], ['a.cs:1-2'])
            with self.assertRaises(ValueError): patrol.judged('Не знаю', folder)

    def test_model_is_told_what_was_declined(self):
        rows = [('net-told', patrol.conform.NO, 'нет', 'Сказано')]
        said = patrol.task('.', rows, [], [one('feedback-journal', 'b.cs', why='Там готовые фразы')])
        self.assertIn('- feedback-journal, b.cs: Там готовые фразы', said)
        for program in json.loads((patrol.conform.GARDEN / 'docs/family.json').read_text('utf-8')):
            for no in program.get('declined', []):
                self.assertIn(no['rule'], {name for name, *_ in patrol.conform.rules()})
                self.assertTrue(no['where'] and no['why'])

    def test_what_was_declined_is_not_remembered(self):
        with tempfile.TemporaryDirectory() as folder:
            old = {'read': {'commit': 'x', 'marks': {}, 'found': [one('words-danger', 'src/a.xaml:6'), one('words-danger', 'src/b.xaml:6'), one('net-told', 'src/a.xaml')]}}
            got = patrol.look(folder, old, None, [one('words-danger', 'src/a.xaml')])  # Even when nobody reads the code.
            self.assertEqual([(kept['rule'], kept['where']) for kept in got['read']['found']], [('words-danger', 'src/b.xaml:6'), ('net-told', 'src/a.xaml')])
            self.assertIsNone(patrol.look(folder, {}, None, [one('words-danger')])['read'])

    def test_only_the_new_is_read(self):
        git = lambda *words: patrol.run('git', '-C', folder, '-c', 'user.name=t', '-c', 'user.email=t@t', *words)
        with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as folder:
            git('init', '-q'); pathlib.Path(folder, 'a.cs').write_text('1\n', 'utf-8'); git('add', '.'); git('commit', '-qm', '1')
            diffs = []
            def answer(folder, *_, **more): diffs.append(pathlib.Path(folder, patrol.DIFF).is_file()); return [one('words-danger')]
            reader = mock.Mock(side_effect=answer)
            first = patrol.look(folder, {}, reader)
            self.assertEqual(patrol.look(folder, first, reader)['read'], first['read'])
            self.assertEqual(reader.call_count, 1)
            older = json.loads(json.dumps(first)); older['read']['marks'].pop('feedback-journal')  # A requirement that was not there.
            self.assertEqual(patrol.look(folder, older, reader)['read']['marks'], first['read']['marks'])
            self.assertEqual(reader.call_args.kwargs, {'only': ['feedback-journal']})
            pathlib.Path(folder, 'a.cs').write_text('2\n', 'utf-8'); git('commit', '-qam', '2')
            patrol.look(folder, first, reader)
            self.assertEqual(diffs, [False, False, True])
            self.assertFalse(pathlib.Path(folder, patrol.DIFF).exists())
            again = patrol.look(folder, {'read': {'key': 'old 1', 'found': [one('idle-cpu')]}}, mock.Mock(side_effect=RuntimeError('лимит')))
            self.assertEqual(again['read']['key'], 'old 1')
            self.assertIn('лимит', again['unread'])


if __name__ == '__main__': unittest.main()
