'use strict';
define(['jquery'], function ($) {
    var util;
    var root;
    var state;
    var searchTimer;

    function service() {
        util.sf.moduleRoot = '40Fingers/Impersonator';
        util.sf.controller = 'Impersonator';
        return util.sf;
    }

    function messageFrom(xhr) {
        if (xhr && xhr.responseJSON && (xhr.responseJSON.message || xhr.responseJSON.Message)) {
            return xhr.responseJSON.message || xhr.responseJSON.Message;
        }
        return 'The request failed.';
    }

    function showError(text) {
        root.find('.impersonator-error').text(text || '').toggle(!!text);
    }

    function person(user) {
        if (!user) {
            return 'Unknown user';
        }
        var name = user.displayName || user.username || 'Anonymous';
        if (user.username) {
            return name + ' (' + user.username + ', ' + user.userId + ')';
        }
        return name;
    }

    function renderState() {
        if (!state) {
            root.find('.impersonator-status').text('Impersonation is not available.');
            return;
        }

        var text = 'Viewing as ' + person(state.currentUser) + '. Original user is ' + person(state.originalUser) + '.';
        root.find('.impersonator-status').text(text);
        root.find('.impersonator-back').toggle(!!state.isImpersonating);
    }

    function reloadSite() {
        window.top.location.reload();
    }

    function switchTo(body) {
        showError('');
        service().post('Switch', body, reloadSite, function (xhr) {
            showError(messageFrom(xhr));
        });
    }

    function renderResults(users) {
        var list = root.find('.impersonator-results');
        list.empty();
        $.each(users || [], function (_, user) {
            var button = $('<button type="button"></button>').text(person(user));
            button.on('click', function () {
                switchTo({ userId: user.userId });
            });
            list.append($('<li></li>').append(button));
        });
    }

    function search(term) {
        service().get('Search', { q: term }, function (users) {
            renderResults(users);
        }, function (xhr) {
            showError(messageFrom(xhr));
        }, null, null, true);
    }

    function loadState() {
        service().get('GetState', {}, function (data) {
            state = data;
            renderState();
        }, function (xhr) {
            state = null;
            renderState();
            showError(messageFrom(xhr));
        });
    }

    function wire() {
        var input = root.find('.impersonator-search');
        input.on('input', function () {
            var term = $.trim(input.val());
            clearTimeout(searchTimer);
            if (!term) {
                renderResults([]);
                return;
            }
            searchTimer = setTimeout(function () {
                search(term);
            }, 250);
        });

        input.on('keydown', function (event) {
            if (event.keyCode === 13) {
                event.preventDefault();
                root.find('.impersonator-switch').trigger('click');
            }
        });

        root.find('.impersonator-switch').on('click', function () {
            var term = $.trim(input.val());
            if (!term) {
                showError('Enter a username or user id.');
                return;
            }
            switchTo({ userName: term });
        });

        root.find('.impersonator-anonymous').on('click', function () {
            switchTo({ anonymous: true });
        });

        root.find('.impersonator-back').on('click', function () {
            showError('');
            service().post('SwitchBack', {}, reloadSite, function (xhr) {
                showError(messageFrom(xhr));
            });
        });
    }

    return {
        init: function (wrapper, utility, params, callback) {
            util = utility;
            root = $(wrapper);
            wire();
            loadState();
            if (typeof callback === 'function') {
                callback();
            }
        },
        load: function (params, callback) {
            loadState();
            if (typeof callback === 'function') {
                callback();
            }
        }
    };
});
